import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { ExaminationRow, ResultsSummary, SittingRow, VenueRow } from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

export function ExamsScreen() {
  const [exams, setExams] = useState<ExaminationRow[] | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadExams = useCallback(async () => {
    setError(null);
    try {
      setExams(await api.examinations());
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load examinations.");
    }
  }, []);

  useEffect(() => {
    void loadExams();
  }, [loadExams]);

  const selected = exams?.find((e) => e.publicId === selectedId) ?? null;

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
                  <button className={`exam-row ${selectedId === e.publicId ? "active" : ""}`} onClick={() => setSelectedId(e.publicId)}>
                    <div className="strong">{e.title}</div>
                    <div className="muted small">{e.code} · {e.kind} · <span className="badge sm">{e.status}</span></div>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </section>
        <section className="panel detail-panel">
          {selected ? <ExamDetail exam={selected} onChanged={loadExams} /> : <p className="muted">Select an examination.</p>}
        </section>
      </div>
    </div>
  );
}

// Examination lifecycle (docs/05): Draft → Scheduled → RegistrationOpen → RegistrationClosed → Locked → Live.
interface Transition { label: string; perm: string; run: (id: string) => Promise<unknown>; confirm?: string; }
const TRANSITIONS: Record<number, Transition> = {
  0: { label: "Schedule", perm: P.ExaminationsSchedule, run: (id) => api.scheduleExam(id) },
  1: { label: "Publish (open registration)", perm: P.ExaminationsPublish, run: (id) => api.publishExam(id) },
  2: { label: "Close registration", perm: P.ExaminationsSchedule, run: (id) => api.closeRegistration(id) },
  3: { label: "Lock & generate papers", perm: P.ExaminationsSchedule, run: (id) => api.lockExam(id), confirm: "Lock this examination and generate every approved candidate's paper from the frozen snapshot? This cannot be undone." },
  4: { label: "Go live", perm: P.ExaminationsPublish, run: (id) => api.goLiveExam(id) },
};

function ExamDetail({ exam, onChanged }: { exam: ExaminationRow; onChanged: () => Promise<void> }) {
  const { can } = useSession();
  const [summary, setSummary] = useState<ResultsSummary | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  const loadSummary = useCallback(async () => {
    try {
      setSummary(await api.resultsSummary(exam.publicId));
    } catch {
      setSummary(null);
    }
  }, [exam.publicId]);

  useEffect(() => {
    setSummary(null);
    setNotice(null);
    setError(null);
    void loadSummary();
  }, [loadSummary]);

  async function act(fn: () => Promise<unknown>, ok: string, confirmMsg?: string) {
    if (confirmMsg && !window.confirm(confirmMsg)) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const r = await fn();
      const generated = (r as { papersGenerated?: number } | undefined)?.papersGenerated;
      setNotice(generated !== undefined ? `${ok} ${generated} candidate paper(s) generated.` : ok);
      await onChanged();
      await loadSummary();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Action failed.");
    } finally {
      setBusy(false);
    }
  }

  const transition = TRANSITIONS[exam.statusCode];

  return (
    <div>
      <div className="detail-head">
        <h2>{exam.title}</h2>
        <span className="muted small">{exam.code} · {exam.kind} · <span className="badge sm">{exam.status}</span> · release: {exam.resultReleasePolicy}</span>
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}

      <h3>Lifecycle</h3>
      <div className="windows">
        <Window label="Registration" from={exam.registrationOpensUtc} to={exam.registrationClosesUtc} />
        <Window label="Exam window" from={exam.windowOpensUtc} to={exam.windowClosesUtc} />
      </div>
      <div className="actions">
        {transition ? (
          can(transition.perm) ? (
            <button className="primary" disabled={busy} onClick={() => void act(() => transition.run(exam.publicId), `Examination ${transition.label.toLowerCase()}d.`, transition.confirm)}>
              {busy ? "Working…" : transition.label}
            </button>
          ) : (
            <span className="muted small">Next step “{transition.label}” requires additional permission.</span>
          )
        ) : (
          <span className="muted small">No lifecycle action available in this state.</span>
        )}
      </div>

      <Sittings exam={exam} />

      {summary && summary.total > 0 && (
        <>
          <h3>Results</h3>
          <div className="stat-row">
            <Stat label="Results" value={summary.total} />
            <Stat label="Pass" value={summary.pass} tone="ok" />
            <Stat label="Fail" value={summary.fail} tone="bad" />
            <Stat label="Withheld" value={summary.withheld} />
            <Stat label="Released" value={summary.released} tone="ok" />
            <Stat label="Pending" value={summary.pending} tone={summary.pending > 0 ? "warn" : undefined} />
          </div>
          <div className="averages">
            <span>Average <strong>{fmtPct(summary.averagePercent)}</strong></span>
            <span>High <strong>{fmtPct(summary.highestPercent)}</strong></span>
            <span>Low <strong>{fmtPct(summary.lowestPercent)}</strong></span>
          </div>
          <div className="actions">
            {can(P.ResultsRelease) && (
              <button className="primary" disabled={busy || summary.pending === 0} onClick={() => void act(() => api.releaseExamResults(exam.publicId), "All pending results released.")}>
                {`Release ${summary.pending} pending`}
              </button>
            )}
            {can(P.ResultsExport) && <a className="button" href={api.exportResultsUrl(exam.publicId)}>Export CSV</a>}
          </div>
        </>
      )}
    </div>
  );
}

function Sittings({ exam }: { exam: ExaminationRow }) {
  const { can } = useSession();
  const [sittings, setSittings] = useState<SittingRow[] | null>(null);
  const [venues, setVenues] = useState<VenueRow[]>([]);
  const [adding, setAdding] = useState(false);
  const [venue, setVenue] = useState("");
  const [starts, setStarts] = useState("");
  const [lastStart, setLastStart] = useState("");
  const [capacity, setCapacity] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      setSittings(await api.sittings(exam.publicId));
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load sittings.");
    }
  }, [exam.publicId]);

  useEffect(() => {
    setAdding(false);
    void load();
    if (can(P.SittingsSetTime)) {
      api.venues().then(setVenues).catch(() => setVenues([]));
    }
  }, [load, can]);

  async function add() {
    setError(null);
    if (!venue || !starts || !lastStart) {
      setError("Venue and both times are required.");
      return;
    }
    setBusy(true);
    try {
      await api.addSitting(exam.publicId, {
        examVenuePublicId: venue,
        startsUtc: new Date(starts).toISOString(),
        lastStartUtc: new Date(lastStart).toISOString(),
        capacity: capacity ? Number(capacity) : undefined,
      });
      setAdding(false);
      setVenue(""); setStarts(""); setLastStart(""); setCapacity("");
      await load();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not add the sitting.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="sittings">
      <div className="sittings-head">
        <h3>Venue sittings</h3>
        {can(P.SittingsSetTime) && !adding && <button className="sm" onClick={() => setAdding(true)} disabled={venues.length === 0}>Add sitting</button>}
      </div>
      {error && <p className="error">{error}</p>}
      {sittings === null ? (
        <p className="muted">Loading…</p>
      ) : sittings.length === 0 ? (
        <p className="muted small">No sittings scheduled.</p>
      ) : (
        <table className="table compact">
          <thead><tr><th>Venue</th><th>Starts</th><th>Last start</th><th className="num">Capacity</th></tr></thead>
          <tbody>
            {sittings.map((s) => (
              <tr key={s.publicId}>
                <td>{s.venueName ?? s.venueCode ?? "—"}</td>
                <td className="nowrap">{new Date(s.startsUtc).toLocaleString()}</td>
                <td className="nowrap">{new Date(s.lastStartUtc).toLocaleString()}</td>
                <td className="num">{s.capacity ?? "—"}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {adding && (
        <div className="sitting-form">
          <select value={venue} onChange={(e) => setVenue(e.target.value)}>
            <option value="">Select venue…</option>
            {venues.map((v) => <option key={v.publicId} value={v.publicId}>{v.code} — {v.name}</option>)}
          </select>
          <label className="inline"><span>Starts</span><input type="datetime-local" value={starts} onChange={(e) => setStarts(e.target.value)} /></label>
          <label className="inline"><span>Last start</span><input type="datetime-local" value={lastStart} onChange={(e) => setLastStart(e.target.value)} /></label>
          <label className="inline"><span>Capacity</span><input type="number" value={capacity} onChange={(e) => setCapacity(e.target.value)} placeholder="optional" /></label>
          <div className="sitting-actions">
            <button onClick={() => setAdding(false)}>Cancel</button>
            <button className="primary" disabled={busy} onClick={() => void add()}>{busy ? "Adding…" : "Add"}</button>
          </div>
        </div>
      )}
    </div>
  );
}

function Window({ label, from, to }: { label: string; from: string; to: string }) {
  return (
    <div className="window">
      <div className="window-label">{label}</div>
      <div className="window-range">{new Date(from).toLocaleString()} → {new Date(to).toLocaleString()}</div>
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
