import { useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { Overview } from "../api/types";

export function OverviewScreen() {
  const [data, setData] = useState<Overview | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let live = true;
    api.overview()
      .then((d) => { if (live) setData(d); })
      .catch((e) => { if (live) setError(e instanceof ApiException ? e.message : "Could not load overview."); });
    return () => { live = false; };
  }, []);

  return (
    <div className="screen">
      <div className="screen-head">
        <h1>Platform overview</h1>
      </div>

      {error && <div className="panel"><p className="error">{error}</p></div>}

      {data && (
        <>
          <div className="stat-row">
            <div className="stat">
              <div className="stat-value">{data.institutions.total}</div>
              <div className="stat-label">Institutions</div>
              <div className="stat-sub">{data.institutions.active} active · {data.institutions.suspended} suspended</div>
            </div>
            <div className="stat stat-ok">
              <div className="stat-value">{data.administrators}</div>
              <div className="stat-label">Active administrators</div>
            </div>
            <div className="stat">
              <div className="stat-value">{data.examinations.toLocaleString()}</div>
              <div className="stat-label">Examinations</div>
            </div>
            <div className="stat">
              <div className="stat-value">{data.students.toLocaleString()}</div>
              <div className="stat-label">Students</div>
            </div>
          </div>

          <div className="panel">
            <h2>Scope</h2>
            <p className="muted">
              The Super Admin console sits above every tenant. Figures here span all institutions regardless of
              tenant isolation. Platform actions — creating administrators, suspending an institution — are
              re-confirmed with your authenticator and written to the tamper-evident audit trail.
            </p>
          </div>
        </>
      )}

      {!data && !error && <div className="panel"><p className="muted">Loading…</p></div>}
    </div>
  );
}
