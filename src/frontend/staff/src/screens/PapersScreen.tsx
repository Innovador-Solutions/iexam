import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { PaperRow, PaperValidation, ReviewAction } from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";
import { ConfigurePaperModal, CreatePaperModal } from "./PaperAuthoring";

export function PapersScreen() {
  const { can } = useSession();
  const [papers, setPapers] = useState<PaperRow[] | null>(null);
  const [selected, setSelected] = useState<PaperRow | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      const rows = await api.papers();
      setPapers(rows);
      setSelected((cur) => (cur ? rows.find((p) => p.publicId === cur.publicId) ?? null : null));
      return rows;
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load papers.");
      return [];
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  return (
    <div className="screen">
      <header className="screen-head">
        <h1>Papers</h1>
        {can(P.PapersCreate) && <button className="primary" onClick={() => setShowCreate(true)}>New paper</button>}
      </header>
      {error && <p className="error">{error}</p>}
      {showCreate && (
        <CreatePaperModal
          onClose={() => setShowCreate(false)}
          onDone={async (code) => {
            setShowCreate(false);
            const rows = await load();
            setSelected(rows.find((p) => p.code === code) ?? null);
          }}
        />
      )}
      <div className="split">
        <section className="panel list-panel">
          {papers === null ? (
            <p className="muted">Loading…</p>
          ) : papers.length === 0 ? (
            <p className="muted">No papers yet.</p>
          ) : (
            <ul className="exam-list">
              {papers.map((p) => (
                <li key={p.publicId}>
                  <button className={`exam-row ${selected?.publicId === p.publicId ? "active" : ""}`} onClick={() => setSelected(p)}>
                    <div className="strong">{p.title}</div>
                    <div className="muted small">{p.code} · {p.examType} · {p.version ? <span className="badge sm">{p.version.status}</span> : "no version"}</div>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </section>
        <section className="panel detail-panel">
          {selected ? <PaperDetail paper={selected} onChanged={load} /> : <p className="muted">Select a paper.</p>}
        </section>
      </div>
    </div>
  );
}

function PaperDetail({ paper, onChanged }: { paper: PaperRow; onChanged: () => Promise<unknown> }) {
  const { can } = useSession();
  const [validation, setValidation] = useState<PaperValidation | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showConfigure, setShowConfigure] = useState(false);
  const v = paper.version;

  useEffect(() => {
    setValidation(null);
    setError(null);
    setNotice(null);
  }, [paper.publicId]);

  async function run<T>(fn: () => Promise<T>, ok?: string): Promise<T | undefined> {
    setError(null);
    setNotice(null);
    setBusy(true);
    try {
      const r = await fn();
      if (ok) setNotice(ok);
      return r;
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Action failed.");
      return undefined;
    } finally {
      setBusy(false);
    }
  }

  async function validate() {
    if (!v) return;
    const r = await run(() => api.validatePaper(v.publicId));
    if (r) setValidation(r);
  }

  async function submit() {
    if (!v) return;
    await run(() => api.submitPaper(v.publicId), "Submitted for review.");
    await onChanged();
  }

  async function review(action: ReviewAction) {
    if (!v) return;
    await run(() => api.reviewPaper(v.publicId, action, action === "Approve" ? undefined : `${action} by reviewer`),
      action === "Approve" ? "Paper approved and frozen (snapshot)." : `Paper ${action.toLowerCase()}ed.`);
    await onChanged();
  }

  if (!v) {
    return <p className="muted">This paper has no version yet.</p>;
  }

  const editable = v.status === "Draft" || v.status === "Returned";
  const canConfigure = editable && can(P.PapersCreate);
  const canSubmit = editable && can(P.PapersSubmit);
  const canReview = (v.status === "Submitted" || v.status === "InReview") && can(P.PapersReview);

  return (
    <div>
      <div className="detail-head">
        <h2>{paper.title}</h2>
        <span className="muted small">{paper.code} · {paper.examType} · v{v.versionNo} · <span className="badge sm">{v.status}</span></span>
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}

      <div className="stat-row">
        <Stat label="Mode" value={v.mode} />
        <Stat label="Questions" value={v.totalQuestions} />
        <Stat label="Marks" value={v.totalMarks} />
        <Stat label="Duration" value={`${v.durationMinutes}m`} />
        <Stat label="Passing" value={`${v.passingPercent}%`} />
      </div>

      <div className="actions">
        {canConfigure && <button disabled={busy} onClick={() => setShowConfigure(true)}>Configure</button>}
        <button disabled={busy} onClick={() => void validate()}>Validate</button>
        {canSubmit && <button className="primary" disabled={busy} onClick={() => void submit()}>Submit for review</button>}
        {canReview && (
          <>
            <button className="primary" disabled={busy} onClick={() => void review("Approve")}>Approve</button>
            <button disabled={busy} onClick={() => void review("Return")}>Return</button>
            <button className="danger" disabled={busy} onClick={() => void review("Reject")}>Reject</button>
          </>
        )}
      </div>

      {validation && (
        <div className={`validation ${validation.isValid ? "ok" : "bad"}`}>
          <h3>{validation.isValid ? "✓ Valid — ready to submit" : "✗ Not valid"}</h3>
          {validation.problems.length > 0 && (
            <ul className="problems">{validation.problems.map((p, i) => <li key={i}>{p}</li>)}</ul>
          )}
          {validation.distribution.length > 0 && (
            <table className="table compact">
              <thead><tr><th>Subject</th><th className="num">Expected</th><th className="num">Rule questions</th><th className="num">Rule marks</th></tr></thead>
              <tbody>
                {validation.distribution.map((d) => (
                  <tr key={d.subjectId}>
                    <td>#{d.subjectId}</td><td className="num">{d.expectedQuestions}</td>
                    <td className="num">{d.ruleQuestions}</td><td className="num">{d.ruleMarks}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
      )}

      {showConfigure && (
        <ConfigurePaperModal
          paper={paper}
          onClose={() => setShowConfigure(false)}
          onSaved={onChanged}
        />
      )}
    </div>
  );
}

function Stat({ label, value }: { label: string; value: string | number }) {
  return (
    <div className="stat">
      <div className="stat-value">{value}</div>
      <div className="stat-label">{label}</div>
    </div>
  );
}
