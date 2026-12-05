import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { ExamLiveRow, SystemHealth } from "../api/types";

const EXAM_STATUS: Record<number, string> = { 4: "Locked", 5: "Live", 6: "Suspended" };
const REFRESH_MS = 10_000;

export function DashboardScreen() {
  const [live, setLive] = useState<ExamLiveRow[] | null>(null);
  const [health, setHealth] = useState<SystemHealth | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [updatedAt, setUpdatedAt] = useState<Date | null>(null);

  const load = useCallback(async () => {
    try {
      const [l, h] = await Promise.all([api.live(), api.health()]);
      setLive(l);
      setHealth(h);
      setUpdatedAt(new Date());
      setError(null);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load dashboard data.");
    }
  }, []);

  useEffect(() => {
    void load();
    const id = window.setInterval(() => void load(), REFRESH_MS);
    return () => window.clearInterval(id);
  }, [load]);

  return (
    <div className="screen">
      <header className="screen-head">
        <h1>Operations dashboard</h1>
        <span className="muted small">{updatedAt ? `Updated ${updatedAt.toLocaleTimeString()}` : "Loading…"} · auto-refresh 10s</span>
      </header>
      {error && <p className="error">{error}</p>}

      <section className="panel">
        <h2>System health</h2>
        {health ? (
          <div className="stat-row">
            <Stat label="Outbox pending" value={health.outboxPending} warn={health.outboxPending > 50} />
            <Stat label="Outbox stuck" value={health.outboxStuck} warn={health.outboxStuck > 0} />
            <Stat label="Notifications pending" value={health.notificationsPending} warn={health.notificationsPending > 100} />
            <Stat label="Notifications failed" value={health.notificationsFailed} warn={health.notificationsFailed > 0} />
            <Stat label="Scoring backlog" value={health.scoringBacklog} warn={health.scoringBacklog > 0} />
            <Stat label="Unswept expired" value={health.unsweptExpired} warn={health.unsweptExpired > 0} />
          </div>
        ) : (
          <p className="muted">Loading…</p>
        )}
      </section>

      <section className="panel">
        <h2>Live examinations</h2>
        {live === null ? (
          <p className="muted">Loading…</p>
        ) : live.length === 0 ? (
          <p className="muted">No examinations are currently in a live window.</p>
        ) : (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Examination</th><th>Status</th><th className="num">Registered</th><th className="num">In progress</th>
                  <th className="num">Submitted</th><th className="num">Scored</th><th className="num">Not started</th>
                  <th>Progress</th>
                </tr>
              </thead>
              <tbody>
                {live.map((e) => {
                  const done = e.submitted + e.autoSubmitted + e.scored + e.disqualified;
                  const pct = e.registered > 0 ? Math.min(100, Math.round((done / e.registered) * 100)) : 0;
                  return (
                    <tr key={e.examPublicId}>
                      <td><div className="strong">{e.title}</div><div className="muted small">{e.code}</div></td>
                      <td><span className="badge">{EXAM_STATUS[e.status] ?? e.status}</span></td>
                      <td className="num">{e.registered}</td>
                      <td className="num">{e.inProgress}</td>
                      <td className="num">{e.submitted + e.autoSubmitted}</td>
                      <td className="num">{e.scored}</td>
                      <td className="num">{e.notStarted}</td>
                      <td>
                        <div className="progress"><div className="progress-bar" style={{ width: `${pct}%` }} /></div>
                        <span className="muted small">{pct}%</span>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
}

function Stat({ label, value, warn }: { label: string; value: number; warn?: boolean }) {
  return (
    <div className={`stat ${warn ? "stat-warn" : ""}`}>
      <div className="stat-value">{value}</div>
      <div className="stat-label">{label}</div>
    </div>
  );
}
