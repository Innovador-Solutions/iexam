import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type {
  CampusDto, CourseVersionRow, DocExtractionResult, EnrollmentRow, ExtractedField, InstitutionDto, StudentRow,
} from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

type Tab = "students" | "enrolments";

export function StudentsScreen() {
  const { can } = useSession();
  const tabs: { key: Tab; label: string; show: boolean }[] = [
    { key: "students", label: "Students", show: can(P.StudentsCreate) },
    { key: "enrolments", label: "Enrolments", show: can(P.EnrollmentsCreate) },
  ];
  const visible = tabs.filter((t) => t.show);
  const [tab, setTab] = useState<Tab>(visible[0]?.key ?? "students");

  return (
    <div className="screen">
      <header className="screen-head"><h1>Institution data</h1></header>
      <p className="muted small">Enter candidates and admit them to a course. Matriculation documents are verified before an enrolment is approved.</p>
      <div className="tabs">
        {visible.map((t) => (
          <button key={t.key} className={`tab ${tab === t.key ? "active" : ""}`} onClick={() => setTab(t.key)}>{t.label}</button>
        ))}
      </div>
      {tab === "students" && <StudentsTab />}
      {tab === "enrolments" && <EnrolmentsTab />}
    </div>
  );
}

// ---------------- Students ----------------

function StudentsTab() {
  const [rows, setRows] = useState<StudentRow[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      setRows(await api.students());
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load students.");
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  return (
    <div className="panel">
      <div className="sittings-head">
        <h3 style={{ marginTop: 0 }}>Students</h3>
        <button className="sm primary" onClick={() => setShowCreate(true)}>New student</button>
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}
      {rows === null ? <p className="muted">Loading…</p> : rows.length === 0 ? <p className="muted">No students yet.</p> : (
        <div className="table-wrap">
          <table className="table compact">
            <thead><tr><th>Student #</th><th>Name</th><th>Status</th></tr></thead>
            <tbody>
              {rows.map((s) => (
                <tr key={s.publicId}>
                  <td className="strong nowrap">{s.studentNo}</td>
                  <td>{s.fullName}</td>
                  <td><span className={`badge ${s.status === "Active" ? "badge-ok" : ""}`}>{s.status}</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {showCreate && (
        <CreateStudentModal
          onClose={() => setShowCreate(false)}
          onDone={(msg) => { setShowCreate(false); setNotice(msg); void load(); }}
        />
      )}
    </div>
  );
}

function CreateStudentModal({ onClose, onDone }: { onClose: () => void; onDone: (msg: string) => void }) {
  const [institutions, setInstitutions] = useState<InstitutionDto[]>([]);
  const [campuses, setCampuses] = useState<CampusDto[]>([]);
  const [institutionPublicId, setInstitution] = useState("");
  const [campusPublicId, setCampus] = useState("");
  const [fullName, setFullName] = useState("");
  const [fatherName, setFatherName] = useState("");
  const [dateOfBirth, setDob] = useState("");
  const [cnic, setCnic] = useState("");
  const [email, setEmail] = useState("");
  const [mobile, setMobile] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([api.institutions(1, 200), api.campuses()])
      .then(([insts, camps]) => { setInstitutions(insts.items); setCampuses(camps); })
      .catch((e) => setError(e instanceof ApiException ? e.message : "Could not load institutions/campuses."));
  }, []);

  const campusesForInst = campuses.filter((c) => !institutionPublicId || c.institutionPublicId === institutionPublicId);

  async function submit() {
    if (!institutionPublicId || !campusPublicId || !fullName.trim()) {
      setError("Institution, campus and full name are required.");
      return;
    }
    setBusy(true); setError(null);
    try {
      await api.createStudent({
        institutionPublicId, campusPublicId, fullName: fullName.trim(),
        fatherName: fatherName.trim() || undefined,
        dateOfBirth: dateOfBirth || undefined,
        cnic: cnic.trim() || undefined,
        email: email.trim() || undefined,
        mobile: mobile.trim() || undefined,
      });
      onDone(`Student ${fullName.trim()} created.`);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not create student.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>New student</h2>
        {error && <p className="error">{error}</p>}
        <div className="grid2">
          <label className="block"><span>Institution</span>
            <select value={institutionPublicId} onChange={(e) => { setInstitution(e.target.value); setCampus(""); }}>
              <option value="">Select…</option>
              {institutions.map((i) => <option key={i.publicId} value={i.publicId}>{i.code} — {i.name}</option>)}
            </select>
          </label>
          <label className="block"><span>Campus</span>
            <select value={campusPublicId} onChange={(e) => setCampus(e.target.value)} disabled={!institutionPublicId}>
              <option value="">Select…</option>
              {campusesForInst.map((c) => <option key={c.publicId} value={c.publicId}>{c.code} — {c.name}</option>)}
            </select>
          </label>
          <label className="block"><span>Full name</span><input value={fullName} onChange={(e) => setFullName(e.target.value)} /></label>
          <label className="block"><span>Father's name</span><input value={fatherName} onChange={(e) => setFatherName(e.target.value)} /></label>
          <label className="block"><span>Date of birth</span><input type="date" value={dateOfBirth} onChange={(e) => setDob(e.target.value)} /></label>
          <label className="block"><span>CNIC / B-Form</span><input value={cnic} onChange={(e) => setCnic(e.target.value)} placeholder="stored encrypted" /></label>
          <label className="block"><span>Email</span><input type="email" value={email} onChange={(e) => setEmail(e.target.value)} /></label>
          <label className="block"><span>Mobile</span><input value={mobile} onChange={(e) => setMobile(e.target.value)} /></label>
        </div>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Creating…" : "Create student"}</button>
        </div>
      </div>
    </div>
  );
}

// ---------------- Enrolments ----------------

const DOC_READY = new Set(["Draft", "DocsPending", "UnderVerification"]);

function EnrolmentsTab() {
  const { can } = useSession();
  const [rows, setRows] = useState<EnrollmentRow[] | null>(null);
  const [selected, setSelected] = useState<EnrollmentRow | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      const data = await api.enrollments();
      setRows(data);
      setSelected((cur) => (cur ? data.find((e) => e.publicId === cur.publicId) ?? null : null));
      return data;
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load enrolments.");
      return [];
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  return (
    <div className="split">
      <section className="panel list-panel">
        <div className="sittings-head">
          <h3 style={{ marginTop: 0 }}>Enrolments</h3>
          <button className="sm primary" onClick={() => setShowCreate(true)}>New</button>
        </div>
        {error && <p className="error">{error}</p>}
        {rows === null ? <p className="muted">Loading…</p> : rows.length === 0 ? <p className="muted">No enrolments yet.</p> : (
          <ul className="exam-list">
            {rows.map((e) => (
              <li key={e.publicId}>
                <button className={`exam-row ${selected?.publicId === e.publicId ? "active" : ""}`} onClick={() => setSelected(e)}>
                  <div className="strong">{e.fullName ?? e.enrollmentNo}</div>
                  <div className="muted small">{e.enrollmentNo} · {e.courseLabel ?? "—"} · <span className="badge sm">{e.status}</span></div>
                </button>
              </li>
            ))}
          </ul>
        )}
        {showCreate && (
          <CreateEnrolmentModal
            onClose={() => setShowCreate(false)}
            onDone={async (pid) => { setShowCreate(false); const data = await load(); setSelected(data.find((e) => e.publicId === pid) ?? null); }}
          />
        )}
      </section>
      <section className="panel detail-panel">
        {selected
          ? <EnrolmentDetail key={selected.publicId} enrolment={selected} canUpload={can(P.DocumentsUpload)} canVerify={can(P.AcademicMasterVerify)} canSubmit={can(P.EnrollmentsSubmit)} canApprove={can(P.EnrollmentsApprove)} onChanged={load} />
          : <p className="muted">Select an enrolment to manage its documents and workflow.</p>}
      </section>
    </div>
  );
}

function CreateEnrolmentModal({ onClose, onDone }: { onClose: () => void; onDone: (pid: string) => void }) {
  const [students, setStudents] = useState<StudentRow[]>([]);
  const [versions, setVersions] = useState<CourseVersionRow[]>([]);
  const [studentPublicId, setStudent] = useState("");
  const [courseVersionPublicId, setVersion] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([api.students(), api.courseVersions()])
      .then(([s, v]) => { setStudents(s); setVersions(v); })
      .catch((e) => setError(e instanceof ApiException ? e.message : "Could not load students / course versions."));
  }, []);

  async function submit() {
    if (!studentPublicId || !courseVersionPublicId) { setError("Select a student and a course version."); return; }
    setBusy(true); setError(null);
    try {
      const res = await api.createEnrollment({ studentPublicId, courseVersionPublicId });
      onDone(res.publicId);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not create enrolment.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>New enrolment</h2>
        {error && <p className="error">{error}</p>}
        <label className="block"><span>Student</span>
          <select value={studentPublicId} onChange={(e) => setStudent(e.target.value)}>
            <option value="">Select…</option>
            {students.map((s) => <option key={s.publicId} value={s.publicId}>{s.studentNo} — {s.fullName}</option>)}
          </select>
        </label>
        <label className="block"><span>Course version</span>
          <select value={courseVersionPublicId} onChange={(e) => setVersion(e.target.value)}>
            <option value="">Select…</option>
            {versions.map((v) => <option key={v.publicId} value={v.publicId}>{v.courseCode} — {v.courseTitle} v{v.versionNo}</option>)}
          </select>
        </label>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Creating…" : "Create"}</button>
        </div>
      </div>
    </div>
  );
}

function EnrolmentDetail(props: {
  enrolment: EnrollmentRow; canUpload: boolean; canVerify: boolean; canSubmit: boolean; canApprove: boolean;
  onChanged: () => Promise<unknown>;
}) {
  const { enrolment: e } = props;
  const [extraction, setExtraction] = useState<DocExtractionResult | null>(null);
  const [corrections, setCorrections] = useState<Record<string, string>>({});
  const [notes, setNotes] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  async function run(fn: () => Promise<unknown>, ok: string) {
    setError(null); setNotice(null); setBusy(true);
    try { await fn(); setNotice(ok); await props.onChanged(); }
    catch (err) { setError(err instanceof ApiException ? err.message : "Action failed."); }
    finally { setBusy(false); }
  }

  async function onFile(file: File, docType: number) {
    setError(null); setNotice(null); setBusy(true);
    try {
      const base64 = await fileToBase64(file);
      const res = await api.uploadDocument(e.publicId, docType as 0 | 1, base64, file.type || "application/octet-stream");
      setExtraction(res);
      const seed: Record<string, string> = {};
      for (const f of res.fields) seed[f.name] = f.value ?? "";
      setCorrections(seed);
      setNotice(`Document processed by ${res.provider} — review the extracted fields below.`);
      await props.onChanged();
    } catch (err) {
      setError(err instanceof ApiException ? err.message : "Upload failed.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div>
      <div className="detail-head">
        <h2>{e.fullName ?? e.enrollmentNo}</h2>
        <span className="muted small">{e.enrollmentNo} · {e.courseLabel ?? "—"} · <span className="badge sm">{e.status}</span></span>
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}

      {props.canUpload && DOC_READY.has(e.status) && (
        <div className="scan-panel">
          <strong className="small">Upload Matriculation document</strong>
          <div className="scan-row">
            <UploadButton label="Marksheet" docType={0} disabled={busy} onFile={onFile} />
            <UploadButton label="Pass certificate" docType={1} disabled={busy} onFile={onFile} />
          </div>
          <p className="muted small">Scanned image or PDF; the OCR extractor reads the key fields for verification.</p>
        </div>
      )}

      {extraction && (
        <div className="block" style={{ marginTop: 12 }}>
          <strong className="small">Extracted fields (min. confidence {Math.round(extraction.minConfidence * 100)}%)</strong>
          {extraction.fields.length === 0 ? <p className="muted small">No fields extracted.</p> : (
            <div className="table-wrap">
              <table className="table compact">
                <thead><tr><th>Field</th><th>Value (correct if needed)</th><th className="num">Confidence</th></tr></thead>
                <tbody>
                  {extraction.fields.map((f: ExtractedField) => (
                    <tr key={f.name}>
                      <td className="nowrap">{f.name}</td>
                      <td><input className="mini-wide" value={corrections[f.name] ?? ""} onChange={(ev) => setCorrections((c) => ({ ...c, [f.name]: ev.target.value }))} /></td>
                      <td className="num"><ConfidencePill value={f.confidence} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      {props.canVerify && (
        <div className="block" style={{ marginTop: 10 }}>
          <label className="block"><span>Discrepancy notes (optional)</span>
            <input value={notes} onChange={(ev) => setNotes(ev.target.value)} placeholder="Any correction or mismatch noted during verification" />
          </label>
        </div>
      )}

      <div className="actions">
        {props.canVerify && (e.status === "UnderVerification" || e.status === "DocsPending" || e.status === "Draft") && (
          <button disabled={busy} onClick={() => void run(() => api.verifyEnrollment(e.publicId, corrections, notes || undefined), "Documents verified and approved.")}>Verify documents</button>
        )}
        {props.canSubmit && (e.status === "Verified" || e.status === "Draft" || e.status === "DocsPending") && (
          <button className="primary" disabled={busy} onClick={() => void run(() => api.submitEnrollment(e.publicId), "Enrolment submitted.")}>Submit</button>
        )}
        {props.canApprove && e.status === "Submitted" && (
          <button className="primary" disabled={busy} onClick={() => void run(() => api.approveEnrollment(e.publicId), "Enrolment approved.")}>Approve</button>
        )}
      </div>
    </div>
  );
}

function UploadButton({ label, docType, disabled, onFile }: { label: string; docType: number; disabled: boolean; onFile: (f: File, d: number) => void }) {
  return (
    <label className={`sm btn-upload ${disabled ? "disabled" : ""}`}>
      {label}
      <input type="file" accept="image/*,.pdf" style={{ display: "none" }} disabled={disabled}
        onChange={(e) => { const f = e.target.files?.[0]; if (f) onFile(f, docType); e.target.value = ""; }} />
    </label>
  );
}

function ConfidencePill({ value }: { value: number }) {
  const pct = Math.round(value * 100);
  const tone = pct >= 80 ? "ok" : pct >= 50 ? "warn" : "bad";
  return <span className={`badge ${`badge-${tone}`}`}>{pct}%</span>;
}

function fileToBase64(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => {
      const s = String(reader.result);
      const comma = s.indexOf(",");
      resolve(comma >= 0 ? s.slice(comma + 1) : s);
    };
    reader.onerror = () => reject(new Error("Could not read the file."));
    reader.readAsDataURL(file);
  });
}
