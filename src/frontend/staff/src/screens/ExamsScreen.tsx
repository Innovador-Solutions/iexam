import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { ExaminationRow, ResultsSummary } from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

export function ExamsScreen() {
  const [exams, setExams] = useState<ExaminationRow[] | null>(null);
  const [selected, setSelected] = useState<ExaminationRow | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    (async () => {
      try {
        setExams(await api.examinations());
      } catch (e) {
        setError(e instanceof ApiException ? e.message : "Could not load examinations.");
      }
    })();
  }, []);

  return (
    <div className="screen">
      <header className="screen-head"><h1>Examinations</h1></header>
      {error && <p className="error">{error}</p>}
      <div className="split">
        <section className="panel list-panel">
          {exams === null ? (
            <p className="muted">Loading…</p>
          ) : exams.length === 0 ? (
            <p className="muted">No examinations yet.</p>
          ) : (
            <ul className="exam-list">
              {exams.map((e) => (
                <li key={e.publicId}>
                  <button className={`exam-row ${selected?.publicId === e.publicId ? "active" : ""}`} onClick={() => setSelected(e)}>
                    <div className="strong">{e.title}</div>
                    <div className="muted small">{e.code} · {e.kind} · <span className="badge sm">{e.status}</span></div>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </section>
        <section className="panel detail-panel">
          {selected ? <ExamDetail exam={selected} /> : <p className="muted">Select an examination to view results.</p>}
        </section>
      </div>
    </div>
  );
}

function ExamDetail({ exam }: { exam: ExaminationRow }) {
  const { can } = useSession();
  const [summary, setSummary] = useState<ResultsSummary | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  const load = useCallback(async () => {
    setError(null);
    try {
      setSummary(await api.resultsSummary(exam.publicId));
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load results.");
      setSummary(null);
    }
  }, [exam.publicId]);

  useEffect(() => {
    setSummary(null);
    setNotice(null);
    void load();
  }, [load]);

  async function releaseAll() {
    setBusy(true);
    setNotice(null);
    try {
      await api.releaseExamResults(exam.publicId);
      setNotice("All pending results released.");
      await load();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Release failed.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div>
      <div className="detail-head">
        <h2>{exam.title}</h2>
        <span className="muted small">{exam.code} · {exam.kind} · {exam.status} · release: {exam.resultReleasePolicy}</span>
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}

      {summary && (
        <>
          <div className="stat-row">
            <Stat label="Results" value={summary.total} />
            <Stat label="Pass" value={summary.pass} tone="ok" />
            <Stat label="Fail" value={summary.fail} tone="bad" />
            <Stat label="Absent" value={summary.absent} />
            <Stat label="Withheld" value={summary.withheld} />
            <Stat label="Released" value={summary.released} tone="ok" />
            <Stat label="Pending" value={summary.pending} tone={summary.pending > 0 ? "warn" : undefined} />
          </div>

          <div className="averages">
            <span>Average <strong>{fmtPct(summary.averagePercent)}</strong></span>
            <span>High <strong>{fmtPct(summary.highestPercent)}</strong></span>
            <span>Low <strong>{fmtPct(summary.lowestPercent)}</strong></span>
          </div>

          {summary.grades.length > 0 && (
            <div className="grades">
              <h3>Grade distribution</h3>
              <div className="grade-bars">
                {summary.grades.map((g) => {
                  const max = Math.max(...summary.grades.map((x) => x.count), 1);
                  return (
                    <div key={g.grade} className="grade-bar">
                      <span className="grade-label">{g.grade}</span>
                      <div className="grade-track"><div className="grade-fill" style={{ width: `${(g.count / max) * 100}%` }} /></div>
                      <span className="grade-count">{g.count}</span>
                    </div>
                  );
                })}
              </div>
            </div>
          )}

          <div className="actions">
            {can(P.ResultsRelease) && (
              <button className="primary" disabled={busy || summary.pending === 0} onClick={() => void releaseAll()}>
                {busy ? "Releasing…" : `Release ${summary.pending} pending`}
              </button>
            )}
            {can(P.ResultsExport) && (
              <a className="button" href={api.exportResultsUrl(exam.publicId)}>Export CSV</a>
            )}
          </div>
        </>
      )}
    </div>
  );
}

function Stat({ label, value, tone }: { label: string; value: number; tone?: "ok" | "bad" | "warn" }) {
  return (
    <div className={`stat ${tone ? `stat-${tone}` : ""}`}>
      <div className="stat-value">{value}</div>
      <div className="stat-label">{label}</div>
    </div>
  );
}

function fmtPct(v: number | null): string {
  return v === null ? "—" : `${v.toFixed(1)}%`;
}
