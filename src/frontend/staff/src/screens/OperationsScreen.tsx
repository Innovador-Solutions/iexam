import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { ExaminationRow, OperationsRow, VenueRow } from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

// AttendanceStatus enum (mirror of the backend): NotMarked=0, Present=1, Absent=2, Disqualified=3.
const ATT = { Present: 1, Absent: 2, Disqualified: 3 } as const;

export function OperationsScreen() {
  const [exams, setExams] = useState<ExaminationRow[]>([]);
  const [examId, setExamId] = useState("");
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.examinations().then(setExams).catch((e) =>
      setError(e instanceof ApiException ? e.message : "Could not load examinations."));
  }, []);

  return (
    <div className="screen">
      <header className="screen-head"><h1>Exam operations</h1></header>
      <p className="muted small">Issue exam passwords and admit cards, and manage attendance for each candidate of an examination.</p>
      {error && <p className="error">{error}</p>}
      <div className="filters">
        <select value={examId} onChange={(e) => setExamId(e.target.value)}>
          <option value="">Select an examination…</option>
          {exams.map((e) => <option key={e.publicId} value={e.publicId}>{e.code} — {e.title} ({e.status})</option>)}
        </select>
      </div>
      {examId
        ? <OperationsPanel exam={exams.find((e) => e.publicId === examId)!} />
        : <p className="muted">Choose an examination to manage its candidates.</p>}
    </div>
  );
}

function OperationsPanel({ exam }: { exam: ExaminationRow }) {
  const { can } = useSession();
  const [rows, setRows] = useState<OperationsRow[] | null>(null);
  const [venues, setVenues] = useState<VenueRow[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [secret, setSecret] = useState<{ studentNo: string; password: string; expiresUtc: string } | null>(null);
  const [showScan, setShowScan] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      setRows(await api.operations(exam.publicId));
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load candidates.");
    }
  }, [exam.publicId]);

  useEffect(() => {
    void load();
    if (can(P.AttendanceScan) || can(P.AttendanceManualOverride)) {
      api.venues().then(setVenues).catch(() => { /* venues optional */ });
    }
  }, [load, can]);

  async function act(key: string, fn: () => Promise<unknown>, ok: string) {
    setError(null);
    setNotice(null);
    setBusy(key);
    try {
      await fn();
      setNotice(ok);
      await load();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Action failed.");
    } finally {
      setBusy(null);
    }
  }

  async function issue(r: OperationsRow) {
    setError(null);
    setNotice(null);
    setBusy(`cred:${r.registrationPublicId}`);
    try {
      const res = await api.generateCredential(r.registrationPublicId);
      setSecret({ studentNo: r.studentNo, password: res.password, expiresUtc: res.expiresUtc });
      setNotice(`Credential issued for ${r.studentNo}.`);
      await load();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not issue credential.");
    } finally {
      setBusy(null);
    }
  }

  async function reveal(r: OperationsRow) {
    const reason = window.prompt(`Reason for revealing ${r.studentNo}'s password (audited):`);
    if (!reason) return;
    setError(null);
    setNotice(null);
    setBusy(`reveal:${r.registrationPublicId}`);
    try {
      const res = await api.revealCredential(r.registrationPublicId, reason);
      setSecret({ studentNo: r.studentNo, password: res.password, expiresUtc: r.credentialExpiresUtc ?? "" });
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not reveal credential.");
    } finally {
      setBusy(null);
    }
  }

  const anyAttendance = can(P.AttendanceScan) || can(P.AttendanceManualOverride);

  return (
    <div className="panel" style={{ marginTop: 14 }}>
      <div className="sittings-head">
        <h3 style={{ marginTop: 0 }}>{exam.title}</h3>
        {can(P.AttendanceScan) && <button className="sm" onClick={() => setShowScan((s) => !s)}>{showScan ? "Hide scan" : "Scan admit card"}</button>}
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}

      {secret && (
        <div className="cred-box">
          <div>
            <strong>Exam password for {secret.studentNo}</strong>
            <div className="muted small">Shown once — copy it onto the sealed slip. {secret.expiresUtc ? `Valid until ${fmt(secret.expiresUtc)}.` : ""}</div>
          </div>
          <code className="secret">{secret.password}</code>
          <div className="nowrap">
            <button className="sm" onClick={() => void navigator.clipboard?.writeText(secret.password)}>Copy</button>
            <button className="sm" onClick={() => setSecret(null)}>Dismiss</button>
          </div>
        </div>
      )}

      {showScan && can(P.AttendanceScan) && <ScanPanel venues={venues} onScanned={() => void load()} />}

      {rows === null ? (
        <p className="muted">Loading…</p>
      ) : rows.length === 0 ? (
        <p className="muted">No registrations for this examination.</p>
      ) : (
        <div className="table-wrap">
          <table className="table compact">
            <thead>
              <tr>
                <th>Student #</th><th>Name</th><th>Reg.</th><th>Credential</th><th>Admit card</th><th>Attendance</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((r) => {
                const approved = r.registrationStatus === "Approved";
                return (
                  <tr key={r.registrationPublicId}>
                    <td className="strong nowrap">{r.studentNo}</td>
                    <td>{r.fullName}</td>
                    <td><span className={`badge ${approved ? "badge-ok" : ""}`}>{r.registrationStatus}</span></td>
                    <td className="nowrap">
                      {r.credentialIssued
                        ? <span className="badge badge-ok">Issued</span>
                        : <span className="badge">None</span>}
                      {can(P.CredentialsGenerate) && approved && (
                        <button className="sm" disabled={busy !== null} onClick={() => void issue(r)}>
                          {r.credentialIssued ? "Reissue" : "Issue"}
                        </button>
                      )}
                      {can(P.CredentialsResend) && r.credentialRetrievable && (
                        <button className="sm" disabled={busy !== null} onClick={() => void reveal(r)}>Reveal</button>
                      )}
                    </td>
                    <td className="nowrap">
                      {r.admitCardIssued
                        ? <span className="badge badge-ok">Issued</span>
                        : <span className="badge">None</span>}
                      {can(P.AdmitCardsGenerate) && approved && (
                        <button className="sm" disabled={busy !== null}
                          onClick={() => void act(`ac:${r.registrationPublicId}`, () => api.generateAdmitCard(r.registrationPublicId), `Admit card ${r.admitCardIssued ? "reissued" : "generated"} for ${r.studentNo}.`)}>
                          {r.admitCardIssued ? "Reissue" : "Generate"}
                        </button>
                      )}
                      {can(P.AdmitCardsDownload) && r.admitCardIssued && r.admitCardPublicId && (
                        <a className="sm btn-link" href={api.admitCardPdfUrl(r.admitCardPublicId)} target="_blank" rel="noreferrer">PDF</a>
                      )}
                    </td>
                    <td className="nowrap">
                      <AttendanceBadge status={r.attendanceStatus} />
                      {can(P.AttendanceManualOverride) && approved && (
                        <AttendanceOverride
                          registrationPublicId={r.registrationPublicId}
                          studentNo={r.studentNo}
                          venues={venues}
                          disabled={busy !== null}
                          onDone={(msg) => { setNotice(msg); void load(); }}
                          onError={(msg) => setError(msg)}
                        />
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
          {anyAttendance && venues.length === 0 && (
            <p className="muted small">No venues available — attendance actions need a venue (create one under Organization).</p>
          )}
        </div>
      )}
    </div>
  );
}

function AttendanceOverride(props: {
  registrationPublicId: string; studentNo: string; venues: VenueRow[]; disabled: boolean;
  onDone: (msg: string) => void; onError: (msg: string) => void;
}) {
  const [open, setOpen] = useState(false);
  const [venue, setVenue] = useState("");
  const [status, setStatus] = useState<number>(ATT.Present);
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);

  async function submit() {
    if (!venue) { props.onError("Select a venue for the override."); return; }
    if (!reason.trim()) { props.onError("A reason is required for a manual override."); return; }
    setBusy(true);
    try {
      await api.attendanceOverride(props.registrationPublicId, status, venue, reason.trim());
      props.onDone(`Attendance set for ${props.studentNo}.`);
      setOpen(false); setReason("");
    } catch (e) {
      props.onError(e instanceof ApiException ? e.message : "Override failed.");
    } finally {
      setBusy(false);
    }
  }

  if (!open) {
    return <button className="sm" disabled={props.disabled || props.venues.length === 0} onClick={() => setOpen(true)}>Override</button>;
  }

  return (
    <span className="att-override">
      <select value={venue} onChange={(e) => setVenue(e.target.value)} className="mini-wide">
        <option value="">Venue…</option>
        {props.venues.map((v) => <option key={v.publicId} value={v.publicId}>{v.code} — {v.name}</option>)}
      </select>
      <select value={status} onChange={(e) => setStatus(Number(e.target.value))} className="mini-wide">
        <option value={ATT.Present}>Present</option>
        <option value={ATT.Absent}>Absent</option>
        <option value={ATT.Disqualified}>Disqualified</option>
      </select>
      <input className="mini-wide" placeholder="Reason" value={reason} onChange={(e) => setReason(e.target.value)} />
      <button className="sm primary" disabled={busy} onClick={() => void submit()}>Save</button>
      <button className="sm" disabled={busy} onClick={() => setOpen(false)}>Cancel</button>
    </span>
  );
}

function ScanPanel({ venues, onScanned }: { venues: VenueRow[]; onScanned: () => void }) {
  const [venue, setVenue] = useState("");
  const [token, setToken] = useState("");
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function scan() {
    setError(null); setResult(null);
    if (!venue) { setError("Select the venue the candidate is checking in at."); return; }
    if (!token.trim()) { setError("Paste or scan the admit-card QR token."); return; }
    setBusy(true);
    try {
      const r = await api.attendanceScan(token.trim(), venue);
      setResult(`${r.alreadyPresent ? "Already present" : "Marked present"}: ${r.candidate.studentName} (${r.candidate.studentNo}) — ${r.candidate.institutionName}`);
      setToken("");
      onScanned();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Scan failed.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="scan-panel">
      <div className="muted small">Scan a candidate's admit-card QR at the centre to mark them present. The token is the signed string embedded in the QR.</div>
      <div className="scan-row">
        <select value={venue} onChange={(e) => setVenue(e.target.value)}>
          <option value="">Venue…</option>
          {venues.map((v) => <option key={v.publicId} value={v.publicId}>{v.code} — {v.name}</option>)}
        </select>
        <input placeholder="QR token" value={token} onChange={(e) => setToken(e.target.value)} />
        <button className="primary" disabled={busy} onClick={() => void scan()}>{busy ? "Scanning…" : "Mark present"}</button>
      </div>
      {result && <p className="notice">{result}</p>}
      {error && <p className="error">{error}</p>}
    </div>
  );
}

function AttendanceBadge({ status }: { status: string }) {
  const tone = status === "Present" ? "ok" : status === "Absent" ? "warn" : status === "Disqualified" ? "bad" : "";
  return <span className={`badge ${tone ? `badge-${tone}` : ""}`}>{status === "NotMarked" ? "Not marked" : status}</span>;
}

function fmt(iso: string) {
  const d = new Date(iso);
  return isNaN(d.getTime()) ? iso : d.toLocaleString();
}
