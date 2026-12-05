import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { ExaminationRow, RegistrationRow, StudentRow } from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

export function RegistrationsScreen() {
  const [exams, setExams] = useState<ExaminationRow[]>([]);
  const [examId, setExamId] = useState("");
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.examinations().then(setExams).catch((e) =>
      setError(e instanceof ApiException ? e.message : "Could not load examinations."));
  }, []);

  return (
    <div className="screen">
      <header className="screen-head"><h1>Registrations</h1></header>
      {error && <p className="error">{error}</p>}
      <div className="filters">
        <select value={examId} onChange={(e) => setExamId(e.target.value)}>
          <option value="">Select an examination…</option>
          {exams.map((e) => <option key={e.publicId} value={e.publicId}>{e.code} — {e.title} ({e.status})</option>)}
        </select>
      </div>
      {examId ? <RegistrationList exam={exams.find((e) => e.publicId === examId)!} /> : <p className="muted">Choose an examination to manage its registrations.</p>}
    </div>
  );
}

const STATUSES = ["Submitted", "Approved", "Rejected", "Cancelled", "Withdrawn"];

function RegistrationList({ exam }: { exam: ExaminationRow }) {
  const { can } = useSession();
  const [rows, setRows] = useState<RegistrationRow[] | null>(null);
  const [filter, setFilter] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showRegister, setShowRegister] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      setRows(await api.registrations(exam.publicId, filter || undefined));
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load registrations.");
    }
  }, [exam.publicId, filter]);

  useEffect(() => {
    void load();
  }, [load]);

  async function act(fn: () => Promise<unknown>, ok: string) {
    setError(null);
    setNotice(null);
    try {
      await fn();
      setNotice(ok);
      await load();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Action failed.");
    }
  }

  return (
    <div className="panel" style={{ marginTop: 14 }}>
      <div className="sittings-head">
        <h3 style={{ marginTop: 0 }}>{exam.title}</h3>
        {can(P.RegistrationsSubmit) && <button className="sm primary" onClick={() => setShowRegister(true)}>Register candidate</button>}
      </div>
      <div className="filters" style={{ marginBottom: 12 }}>
        <select value={filter} onChange={(e) => setFilter(e.target.value)}>
          <option value="">All statuses</option>
          {STATUSES.map((s) => <option key={s} value={s}>{s}</option>)}
        </select>
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}

      {rows === null ? (
        <p className="muted">Loading…</p>
      ) : rows.length === 0 ? (
        <p className="muted">No registrations{filter ? ` with status ${filter}` : ""}.</p>
      ) : (
        <div className="table-wrap">
          <table className="table compact">
            <thead><tr><th>Student #</th><th>Name</th><th className="num">Attempt</th><th>Status</th><th>Reason</th><th></th></tr></thead>
            <tbody>
              {rows.map((r) => (
                <tr key={r.publicId}>
                  <td className="strong nowrap">{r.studentNo}</td>
                  <td>{r.fullName}</td>
                  <td className="num">{r.attemptNo}</td>
                  <td><StatusBadge status={r.status} /></td>
                  <td className="muted small">{r.rejectionReason ?? ""}</td>
                  <td className="nowrap">
                    {r.status === "Submitted" && (
                      <>
                        {can(P.RegistrationsApprove) && (
                          <button className="sm" onClick={() => void act(() => api.approveRegistration(r.publicId), "Registration approved.")}>Approve</button>
                        )}
                        {can(P.RegistrationsReject) && (
                          <button className="sm danger" onClick={() => {
                            const reason = window.prompt("Reason for rejection:");
                            if (reason) void act(() => api.rejectRegistration(r.publicId, reason), "Registration rejected.");
                          }}>Reject</button>
                        )}
                      </>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {showRegister && (
        <RegisterCandidate
          exam={exam}
          onClose={() => setShowRegister(false)}
          onDone={(msg) => { setShowRegister(false); setNotice(msg); void load(); }}
        />
      )}
    </div>
  );
}

function RegisterCandidate({ exam, onClose, onDone }: { exam: ExaminationRow; onClose: () => void; onDone: (msg: string) => void }) {
  const [students, setStudents] = useState<StudentRow[]>([]);
  const [studentId, setStudentId] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.students().then(setStudents).catch((e) =>
      setError(e instanceof ApiException ? e.message : "Could not load students (needs students.create)."));
  }, []);

  async function submit() {
    if (!studentId) {
      setError("Select a student.");
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api.registerCandidate(exam.publicId, studentId);
      onDone("Candidate registered (eligibility evaluated).");
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Registration failed (candidate may be ineligible or registration is closed).");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>Register candidate</h2>
        <p className="muted small">{exam.code} — {exam.title}. The eligibility engine (35.7-month rule + prior-pass) runs on submit; ineligible candidates are rejected with a reason.</p>
        {error && <p className="error">{error}</p>}
        <label className="block"><span>Student</span>
          <select value={studentId} onChange={(e) => setStudentId(e.target.value)}>
            <option value="">Select…</option>
            {students.map((s) => <option key={s.publicId} value={s.publicId}>{s.studentNo} — {s.fullName}</option>)}
          </select>
        </label>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Registering…" : "Register"}</button>
        </div>
      </div>
    </div>
  );
}

function StatusBadge({ status }: { status: string }) {
  const tone = status === "Approved" ? "ok" : status === "Rejected" ? "bad" : status === "Submitted" ? "warn" : "";
  return <span className={`badge ${tone ? `badge-${tone}` : ""}`}>{status}</span>;
}
