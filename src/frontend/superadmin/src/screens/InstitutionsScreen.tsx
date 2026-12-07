import { useCallback, useEffect, useMemo, useState } from "react";
import { ApiException, api } from "../api/client";
import type { InstitutionRow, InstitutionStatus } from "../api/types";

const STATUS_BADGE: Record<InstitutionStatus, string> = {
  Active: "badge-ok",
  Suspended: "badge-warn",
  Closed: "badge-bad",
};

export function InstitutionsScreen() {
  const [rows, setRows] = useState<InstitutionRow[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [filter, setFilter] = useState("");

  const load = useCallback(async () => {
    try {
      setRows(await api.institutions());
      setError(null);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load institutions.");
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  const visible = useMemo(() => {
    const q = filter.trim().toLowerCase();
    if (!q) return rows;
    return rows.filter((r) => r.name.toLowerCase().includes(q) || r.code.toLowerCase().includes(q));
  }, [rows, filter]);

  async function changeStatus(inst: InstitutionRow, target: InstitutionStatus) {
    const verb = target === "Suspended" ? "suspend" : target === "Closed" ? "close" : "reinstate";
    const reason = window.prompt(`Reason to ${verb} ${inst.name} (recorded in the audit trail):`);
    if (reason === null) return;
    try {
      await api.setInstitutionStatus(inst.publicId, target, reason.trim() || undefined);
      setNotice(`${inst.name} is now ${target.toLowerCase()}.`);
      setError(null);
      await load();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not change status.");
    }
  }

  return (
    <div className="screen">
      <div className="screen-head">
        <h1>Institutions</h1>
        <div className="filters">
          <input placeholder="Filter by name or code…" value={filter} onChange={(e) => setFilter(e.target.value)} />
        </div>
      </div>

      {notice && <div className="panel"><p className="notice">{notice}</p></div>}
      {error && <div className="panel"><p className="error">{error}</p></div>}

      <div className="panel">
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Code</th><th>Name</th><th>Status</th><th className="num">Campuses</th><th>Contact</th><th>Created</th><th></th>
              </tr>
            </thead>
            <tbody>
              {visible.map((r) => (
                <tr key={r.publicId}>
                  <td className="strong">{r.code}</td>
                  <td>{r.name}</td>
                  <td><span className={`badge sm ${STATUS_BADGE[r.status]}`}>{r.status}</span></td>
                  <td className="num">{r.campusCount}</td>
                  <td className="muted">{r.contactEmail ?? "—"}</td>
                  <td className="muted">{new Date(r.createdAtUtc).toLocaleDateString()}</td>
                  <td className="nowrap">
                    {r.status === "Active" ? (
                      <button className="sm danger" onClick={() => void changeStatus(r, "Suspended")}>Suspend</button>
                    ) : r.status === "Suspended" ? (
                      <>
                        <button className="sm" onClick={() => void changeStatus(r, "Active")}>Reinstate</button>
                        <button className="sm danger" onClick={() => void changeStatus(r, "Closed")}>Close</button>
                      </>
                    ) : (
                      <span className="muted small">closed</span>
                    )}
                  </td>
                </tr>
              ))}
              {visible.length === 0 && <tr><td colSpan={7} className="muted">No institutions match.</td></tr>}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
