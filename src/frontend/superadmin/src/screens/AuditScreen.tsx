import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { AuditDetail, AuditRow, AuditVerifyResult } from "../api/types";

const PAGE = 50;

export function AuditScreen() {
  const [rows, setRows] = useState<AuditRow[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [entityType, setEntityType] = useState("");
  const [action, setAction] = useState("");
  const [skip, setSkip] = useState(0);
  const [selected, setSelected] = useState<AuditDetail | null>(null);
  const [verify, setVerify] = useState<AuditVerifyResult | null>(null);
  const [verifying, setVerifying] = useState(false);

  const load = useCallback(async () => {
    try {
      setRows(await api.audit({ entityType: entityType || undefined, action: action || undefined, skip, take: PAGE }));
      setError(null);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load the audit trail.");
    }
  }, [entityType, action, skip]);

  useEffect(() => { void load(); }, [load]);

  async function openDetail(id: number) {
    try {
      setSelected(await api.auditDetail(id));
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load the entry.");
    }
  }

  async function runVerify() {
    setVerifying(true);
    setVerify(null);
    try {
      setVerify(await api.auditVerify());
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Verification failed.");
    } finally {
      setVerifying(false);
    }
  }

  return (
    <div className="screen">
      <div className="screen-head">
        <h1>Audit trail</h1>
        <button className="primary" onClick={() => void runVerify()} disabled={verifying}>
          {verifying ? "Verifying…" : "Verify integrity"}
        </button>
      </div>

      {verify && (
        <div className="panel" style={{ borderColor: verify.intact ? "var(--ok)" : "var(--bad)" }}>
          {verify.intact ? (
            <p className="notice">
              Chain intact — {verify.checked.toLocaleString()} entries verified{verify.truncated ? " (capped at the most recent 10,000)" : ""}.
            </p>
          ) : (
            <p className="error">
              Tampering detected at entry #{verify.brokenAtId} ({verify.kind}): {verify.detail}
            </p>
          )}
        </div>
      )}

      {error && <div className="panel"><p className="error">{error}</p></div>}

      <div className="split">
        <div className="panel list-panel">
          <div className="filters" style={{ marginBottom: 12 }}>
            <input placeholder="Entity type…" value={entityType} onChange={(e) => { setSkip(0); setEntityType(e.target.value); }} />
            <input placeholder="Action…" value={action} onChange={(e) => { setSkip(0); setAction(e.target.value); }} />
          </div>
          <div className="table-wrap">
            <table className="table compact">
              <thead>
                <tr><th>When</th><th>Actor</th><th>Action</th></tr>
              </thead>
              <tbody>
                {rows.map((r) => (
                  <tr key={r.id} className="clickable" onClick={() => void openDetail(r.id)}>
                    <td className="muted nowrap">{new Date(r.occurredAtUtc).toLocaleString()}</td>
                    <td><span className="badge sm">{r.actorType}</span></td>
                    <td className="strong">{r.action}</td>
                  </tr>
                ))}
                {rows.length === 0 && <tr><td colSpan={3} className="muted">No entries.</td></tr>}
              </tbody>
            </table>
          </div>
          <div className="pager">
            <button className="sm" disabled={skip === 0} onClick={() => setSkip(Math.max(0, skip - PAGE))}>Newer</button>
            <span className="muted small">{skip + 1}–{skip + rows.length}</span>
            <button className="sm" disabled={rows.length < PAGE} onClick={() => setSkip(skip + PAGE)}>Older</button>
          </div>
        </div>

        <div className="panel">
          {!selected ? (
            <p className="muted">Select an entry to see its detail and hash chain.</p>
          ) : (
            <div className="audit-detail">
              <h2>{selected.action}</h2>
              <dl>
                <dt>Entry</dt><dd>#{selected.id}</dd>
                <dt>When</dt><dd>{new Date(selected.occurredAtUtc).toLocaleString()}</dd>
                <dt>Actor</dt><dd>{selected.actorType}{selected.actorId != null ? ` · #${selected.actorId}` : ""}{selected.actorRole ? ` · ${selected.actorRole}` : ""}</dd>
                <dt>Entity</dt><dd>{selected.entityType}{selected.entityPublicId ? ` · ${selected.entityPublicId}` : ""}</dd>
                {selected.institutionId != null && <><dt>Institution</dt><dd>#{selected.institutionId}</dd></>}
                {selected.reason && <><dt>Reason</dt><dd>{selected.reason}</dd></>}
                {selected.ipAddress && <><dt>IP</dt><dd className="muted">{selected.ipAddress}</dd></>}
                {selected.correlationId && <><dt>Correlation</dt><dd className="muted">{selected.correlationId}</dd></>}
                <dt>Prev hash</dt><dd><code className="hash">{selected.prevHash || "∅ (day start)"}</code></dd>
                <dt>Hash</dt><dd><code className="hash">{selected.hash}</code></dd>
              </dl>
              {(selected.beforeJson || selected.afterJson) && (
                <div className="diff">
                  <div>
                    <h3>Before</h3>
                    <pre>{pretty(selected.beforeJson)}</pre>
                  </div>
                  <div>
                    <h3>After</h3>
                    <pre>{pretty(selected.afterJson)}</pre>
                  </div>
                </div>
              )}
            </div>
          )}
        </div>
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
