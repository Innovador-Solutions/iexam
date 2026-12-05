import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { AuditDetail, AuditRow } from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

const PAGE = 50;

export function AuditScreen() {
  const { can } = useSession();
  const [rows, setRows] = useState<AuditRow[] | null>(null);
  const [entityType, setEntityType] = useState("");
  const [action, setAction] = useState("");
  const [skip, setSkip] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [detail, setDetail] = useState<AuditDetail | null>(null);
  const [detailError, setDetailError] = useState<string | null>(null);

  const load = useCallback(async () => {
    setError(null);
    try {
      setRows(await api.audit({ entityType: entityType.trim() || undefined, action: action.trim() || undefined, skip, take: PAGE }));
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load the audit trail.");
    }
  }, [entityType, action, skip]);

  useEffect(() => {
    void load();
  }, [load]);

  async function openDetail(row: AuditRow) {
    setDetail(null);
    setDetailError(null);
    if (!can(P.AuditOverrideDetail)) {
      setDetailError("You do not have permission to view change detail.");
      return;
    }
    try {
      setDetail(await api.auditDetail(row.id));
    } catch (e) {
      setDetailError(e instanceof ApiException ? e.message : "Could not load detail.");
    }
  }

  return (
    <div className="screen">
      <header className="screen-head"><h1>Audit trail</h1></header>
      <div className="filters">
        <input placeholder="Entity type (e.g. Result)" value={entityType} onChange={(e) => setEntityType(e.target.value)} />
        <input placeholder="Action (e.g. result.released)" value={action} onChange={(e) => setAction(e.target.value)} />
        <button onClick={() => { setSkip(0); void load(); }}>Filter</button>
      </div>
      {error && <p className="error">{error}</p>}

      <div className="split">
        <section className="panel list-panel">
          <div className="table-wrap">
            <table className="table compact">
              <thead><tr><th>When</th><th>Actor</th><th>Action</th><th>Entity</th><th></th></tr></thead>
              <tbody>
                {(rows ?? []).map((r) => (
                  <tr key={r.id} className="clickable" onClick={() => void openDetail(r)}>
                    <td className="nowrap">{new Date(r.occurredAtUtc).toLocaleString()}</td>
                    <td>{r.actorType}{r.actorRole ? ` · ${r.actorRole}` : ""}</td>
                    <td><code>{r.action}</code></td>
                    <td>{r.entityType}</td>
                    <td>{r.hasDetail ? <span className="badge sm">detail</span> : ""}</td>
                  </tr>
                ))}
                {rows !== null && rows.length === 0 && <tr><td colSpan={5} className="muted">No matching entries.</td></tr>}
              </tbody>
            </table>
          </div>
          <div className="pager">
            <button disabled={skip === 0} onClick={() => setSkip(Math.max(0, skip - PAGE))}>Previous</button>
            <span className="muted small">{skip + 1}–{skip + (rows?.length ?? 0)}</span>
            <button disabled={(rows?.length ?? 0) < PAGE} onClick={() => setSkip(skip + PAGE)}>Next</button>
          </div>
        </section>

        <section className="panel detail-panel">
          {detailError && <p className="error">{detailError}</p>}
          {detail ? (
            <div className="audit-detail">
              <h2><code>{detail.action}</code></h2>
              <dl>
                <dt>When</dt><dd>{new Date(detail.occurredAtUtc).toLocaleString()}</dd>
                <dt>Actor</dt><dd>{detail.actorType}{detail.actorId ? ` #${detail.actorId}` : ""}{detail.actorRole ? ` · ${detail.actorRole}` : ""}</dd>
                <dt>Entity</dt><dd>{detail.entityType} {detail.entityPublicId ?? ""}</dd>
                {detail.reason && <><dt>Reason</dt><dd>{detail.reason}</dd></>}
                {detail.correlationId && <><dt>Correlation</dt><dd><code>{detail.correlationId}</code></dd></>}
              </dl>
              {(detail.beforeJson || detail.afterJson) && (
                <div className="diff">
                  <div><h3>Before</h3><pre>{pretty(detail.beforeJson)}</pre></div>
                  <div><h3>After</h3><pre>{pretty(detail.afterJson)}</pre></div>
                </div>
              )}
              <p className="muted small">Hash chain: {detail.hash ? <code>{detail.hash.slice(0, 16)}…</code> : "—"}</p>
            </div>
          ) : (
            !detailError && <p className="muted">Select an entry to view its detail.</p>
          )}
        </section>
      </div>
    </div>
  );
}

function pretty(json: string | null): string {
  if (!json) return "—";
  try {
    return JSON.stringify(JSON.parse(json), null, 2);
  } catch {
    return json;
  }
}
