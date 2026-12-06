import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { ExamLiveRow, IncidentRow, LiveCandidateRow } from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

type ActionKind = "extend" | "reopen" | "disqualify";

export function LiveControlScreen() {
  const [exams, setExams] = useState<ExamLiveRow[] | null>(null);
  const [examId, setExamId] = useState("");
  const [error, setError] = useState<string | null>(null);

  const loadExams = useCallback(async () => {
    try {
      const live = await api.live();
      setExams(live);
      setExamId((cur) => cur || (live.length === 1 ? live[0].examPublicId : cur));
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load live examinations.");
    }
  }, []);

  useEffect(() => { void loadExams(); }, [loadExams]);

  return (
    <div className="screen">
      <header className="screen-head">
        <h1>Live control</h1>
        <button className="sm" onClick={() => void loadExams()}>Refresh</button>
      </header>
      <p className="muted small">Examinations in a live window (locked, live or suspended). Grant extra time, reopen or disqualify a candidate, and log incidents — every action is audited.</p>
      {error && <p className="error">{error}</p>}
      {exams === null ? (
        <p className="muted">Loading…</p>
      ) : exams.length === 0 ? (
        <p className="muted">No examinations are currently live.</p>
      ) : (
        <>
          <div className="filters">
            <select value={examId} onChange={(e) => setExamId(e.target.value)}>
              <option value="">Select a live examination…</option>
              {exams.map((e) => <option key={e.examPublicId} value={e.examPublicId}>{e.code} — {e.title}</option>)}
            </select>
          </div>
          {examId && <ControlPanel exam={exams.find((e) => e.examPublicId === examId)!} />}
        </>
      )}
    </div>
  );
}

function ControlPanel({ exam }: { exam: ExamLiveRow }) {
  const { can } = useSession();
  const [rows, setRows] = useState<LiveCandidateRow[] | null>(null);
  const [incidents, setIncidents] = useState<IncidentRow[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [action, setAction] = useState<{ kind: ActionKind; row: LiveCandidateRow } | null>(null);
  const [incidentFor, setIncidentFor] = useState<LiveCandidateRow | null>(null);
  const [auto, setAuto] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      const [cands, incs] = await Promise.all([
        api.liveCandidates(exam.examPublicId),
        can(P.MonitoringView) ? api.incidents(exam.examPublicId) : Promise.resolve([] as IncidentRow[]),
      ]);
      setRows(cands);
      setIncidents(incs);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load candidates.");
    }
  }, [exam.examPublicId, can]);

  useEffect(() => { void load(); }, [load]);

  // Optional live auto-refresh for an exam in flight.
  useEffect(() => {
    if (!auto) return;
    const t = setInterval(() => void load(), 15000);
    return () => clearInterval(t);
  }, [auto, load]);

  const canExtend = can(P.TimeExtend);
  const canReopen = can(P.AttemptsReopen);
  const canDisq = can(P.AttemptsDisqualify);
  const canIncident = can(P.IncidentsManage);

  return (
    <div style={{ marginTop: 14 }}>
      <div className="panel">
        <div className="sittings-head">
          <h3 style={{ marginTop: 0 }}>{exam.title}</h3>
          <label className="auto-toggle"><input type="checkbox" checked={auto} onChange={(e) => setAuto(e.target.checked)} /> Auto-refresh</label>
        </div>
        <div className="stat-row">
          <Mini label="Registered" value={exam.registered} />
          <Mini label="Not started" value={exam.notStarted} />
          <Mini label="In progress" value={exam.inProgress} />
          <Mini label="Submitted" value={exam.submitted + exam.autoSubmitted} />
          <Mini label="Disqualified" value={exam.disqualified} />
          <Mini label="Scored" value={exam.scored} />
        </div>
        {error && <p className="error">{error}</p>}
        {notice && <p className="notice">{notice}</p>}

        {rows === null ? (
          <p className="muted">Loading…</p>
        ) : rows.length === 0 ? (
          <p className="muted">No approved candidates for this examination.</p>
        ) : (
          <div className="table-wrap">
            <table className="table compact">
              <thead>
                <tr><th>Student #</th><th>Name</th><th>Institution</th><th>Attempt</th><th>Deadline</th><th>Actions</th></tr>
              </thead>
              <tbody>
                {rows.map((r) => {
                  const s = r.attemptStatus;
                  const showExtend = canExtend && s === "InProgress";
                  const showReopen = canReopen && (s === "Submitted" || s === "AutoSubmitted" || s === "Terminated" || s === "Reopened");
                  const showDisq = canDisq && (s === "InProgress" || s === "Submitted" || s === "AutoSubmitted" || s === "Reopened");
                  return (
                    <tr key={r.registrationPublicId}>
                      <td className="strong nowrap">{r.studentNo}</td>
                      <td>{r.fullName}</td>
                      <td className="muted small">{r.institutionName}</td>
                      <td><AttemptBadge status={s} /></td>
                      <td className="nowrap"><Remaining deadlineUtc={r.deadlineUtc} status={s} /></td>
                      <td className="nowrap">
                        {showExtend && <button className="sm" onClick={() => setAction({ kind: "extend", row: r })}>Extend</button>}
                        {showReopen && <button className="sm" onClick={() => setAction({ kind: "reopen", row: r })}>Reopen</button>}
                        {showDisq && <button className="sm danger" onClick={() => setAction({ kind: "disqualify", row: r })}>Disqualify</button>}
                        {canIncident && <button className="sm" onClick={() => setIncidentFor(r)}>Incident</button>}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {can(P.MonitoringView) && (
        <div className="panel" style={{ marginTop: 14 }}>
          <h3 style={{ marginTop: 0 }}>Incident log</h3>
          {incidents.length === 0 ? (
            <p className="muted">No incidents logged.</p>
          ) : (
            <div className="table-wrap">
              <table className="table compact">
                <thead><tr><th>When</th><th>Type</th><th>Description</th><th>By</th></tr></thead>
                <tbody>
                  {incidents.map((i) => (
                    <tr key={i.id}>
                      <td className="nowrap muted small">{fmt(i.occurredAtUtc)}</td>
                      <td><span className="badge">{i.type ?? "—"}</span></td>
                      <td>{i.description ?? ""}</td>
                      <td className="muted small nowrap">{i.actorRole ?? (i.actorId != null ? `#${i.actorId}` : "—")}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      {action && (
        <ActionModal
          kind={action.kind}
          row={action.row}
          onClose={() => setAction(null)}
          onDone={(msg) => { setAction(null); setNotice(msg); void load(); }}
        />
      )}
      {incidentFor && (
        <IncidentModal
          examPublicId={exam.examPublicId}
          row={incidentFor}
          onClose={() => setIncidentFor(null)}
          onDone={(msg) => { setIncidentFor(null); setNotice(msg); void load(); }}
        />
      )}
    </div>
  );
}

function ActionModal({ kind, row, onClose, onDone }: {
  kind: ActionKind; row: LiveCandidateRow; onClose: () => void; onDone: (msg: string) => void;
}) {
  const [minutes, setMinutes] = useState(15);
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const needsMinutes = kind !== "disqualify";

  const title = kind === "extend" ? "Grant extra time" : kind === "reopen" ? "Reopen attempt" : "Disqualify candidate";

  async function submit() {
    if (!row.attemptPublicId) { setError("This candidate has no attempt to act on."); return; }
    if (!reason.trim()) { setError("A reason is required."); return; }
    if (needsMinutes && (minutes < 1 || minutes > 240)) { setError("Minutes must be between 1 and 240."); return; }
    setBusy(true); setError(null);
    try {
      if (kind === "extend") await api.extendAttempt(row.attemptPublicId, minutes, reason.trim());
      else if (kind === "reopen") await api.reopenAttempt(row.attemptPublicId, minutes, reason.trim());
      else await api.disqualifyAttempt(row.attemptPublicId, reason.trim());
      onDone(`${title} — ${row.studentNo} done.`);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Action failed.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>{title}</h2>
        <p className="muted small">{row.studentNo} — {row.fullName} · attempt {row.attemptStatus}</p>
        {kind === "disqualify" && <p className="muted small">The attempt is terminated and marked disqualified. This is audited and affects the candidate's result.</p>}
        {error && <p className="error">{error}</p>}
        {needsMinutes && (
          <label className="block"><span>{kind === "extend" ? "Extra minutes" : "New window (minutes from now)"}</span>
            <input type="number" min={1} max={240} value={minutes} onChange={(e) => setMinutes(Number(e.target.value))} />
          </label>
        )}
        <label className="block"><span>Reason (audited)</span>
          <input value={reason} onChange={(e) => setReason(e.target.value)} placeholder="e.g. power outage at centre 3" />
        </label>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className={kind === "disqualify" ? "primary danger" : "primary"} disabled={busy} onClick={() => void submit()}>
            {busy ? "Working…" : title}
          </button>
        </div>
      </div>
    </div>
  );
}

function IncidentModal({ examPublicId, row, onClose, onDone }: {
  examPublicId: string; row: LiveCandidateRow; onClose: () => void; onDone: (msg: string) => void;
}) {
  const [type, setType] = useState("Conduct");
  const [description, setDescription] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit() {
    if (!description.trim()) { setError("Describe the incident."); return; }
    setBusy(true); setError(null);
    try {
      await api.raiseIncident(examPublicId, {
        type,
        description: description.trim(),
        attemptPublicId: row.attemptPublicId ?? undefined,
        registrationPublicId: row.registrationPublicId,
      });
      onDone(`Incident logged for ${row.studentNo}.`);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not log incident.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>Log incident</h2>
        <p className="muted small">{row.studentNo} — {row.fullName}</p>
        {error && <p className="error">{error}</p>}
        <label className="block"><span>Type</span>
          <select value={type} onChange={(e) => setType(e.target.value)}>
            {["Conduct", "Technical", "Medical", "Malpractice", "Environment", "Other"].map((t) => <option key={t} value={t}>{t}</option>)}
          </select>
        </label>
        <label className="block"><span>Description</span>
          <textarea rows={3} value={description} onChange={(e) => setDescription(e.target.value)} placeholder="What happened, and any action taken." />
        </label>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Logging…" : "Log incident"}</button>
        </div>
      </div>
    </div>
  );
}

function Remaining({ deadlineUtc, status }: { deadlineUtc: string | null; status: string }) {
  if (status !== "InProgress" || !deadlineUtc) return <span className="muted small">—</span>;
  const ms = new Date(deadlineUtc).getTime() - Date.now();
  if (isNaN(ms)) return <span className="muted small">—</span>;
  if (ms <= 0) return <span className="badge badge-warn">overdue</span>;
  const mins = Math.floor(ms / 60000);
  const h = Math.floor(mins / 60);
  const m = mins % 60;
  return <span className="small">{h > 0 ? `${h}h ` : ""}{m}m left</span>;
}

function AttemptBadge({ status }: { status: string }) {
  const tone = status === "InProgress" ? "ok"
    : status === "Terminated" ? "bad"
    : status === "Scored" ? ""
    : status === "NotStarted" ? "" : "warn";
  const label = status === "NotStarted" ? "Not started"
    : status === "AutoSubmitted" ? "Auto-submitted" : status;
  return <span className={`badge ${tone ? `badge-${tone}` : ""}`}>{label}</span>;
}

function Mini({ label, value }: { label: string; value: number }) {
  return <div className="stat"><div className="stat-value">{value}</div><div className="stat-label">{label}</div></div>;
}

function fmt(iso: string) {
  const d = new Date(iso);
  return isNaN(d.getTime()) ? iso : d.toLocaleString();
}
