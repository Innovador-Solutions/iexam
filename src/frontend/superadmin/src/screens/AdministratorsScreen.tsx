import { useCallback, useEffect, useState, type FormEvent } from "react";
import { ApiException, api } from "../api/client";
import type { AdminRow } from "../api/types";

export function AdministratorsScreen({ currentUserName }: { currentUserName: string }) {
  const [rows, setRows] = useState<AdminRow[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState(false);

  const load = useCallback(async () => {
    try {
      setRows(await api.admins());
      setError(null);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load administrators.");
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  const activeCount = rows.filter((r) => r.status === "Active").length;

  async function toggleStatus(admin: AdminRow) {
    const target = admin.status === "Active" ? "Disabled" : "Active";
    const code = window.prompt(`Enter your current authenticator code to ${target === "Disabled" ? "disable" : "re-enable"} ${admin.userName}:`);
    if (!code) return;
    try {
      await api.setAdminStatus(admin.publicId, target, code.trim());
      setNotice(`${admin.userName} is now ${target.toLowerCase()}.`);
      setError(null);
      await load();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not change status.");
    }
  }

  return (
    <div className="screen">
      <div className="screen-head">
        <h1>Administrators</h1>
        <button className="primary" onClick={() => { setShowCreate(true); setNotice(null); setError(null); }}>New administrator</button>
      </div>

      {notice && <div className="panel"><p className="notice">{notice}</p></div>}
      {error && <div className="panel"><p className="error">{error}</p></div>}

      <div className="panel">
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Username</th><th>Full name</th><th>Email</th><th>MFA</th><th>Status</th><th>Last sign-in</th><th></th>
              </tr>
            </thead>
            <tbody>
              {rows.map((r) => {
                const isSelf = r.userName === currentUserName;
                const lastActive = r.status === "Active" && activeCount <= 1;
                return (
                  <tr key={r.publicId}>
                    <td className="strong">{r.userName}{r.isBreakGlass && <span className="badge sm badge-warn" style={{ marginLeft: 8 }}>break-glass</span>}</td>
                    <td>{r.fullName || <span className="muted">—</span>}</td>
                    <td className="muted">{r.email}</td>
                    <td>{r.mfaEnabled ? <span className="badge sm badge-ok">enrolled</span> : <span className="badge sm badge-warn">pending</span>}</td>
                    <td>{r.status === "Active" ? <span className="badge sm badge-ok">Active</span> : <span className="badge sm badge-bad">Disabled</span>}</td>
                    <td className="muted">{r.lastLoginAtUtc ? new Date(r.lastLoginAtUtc).toLocaleString() : "never"}</td>
                    <td className="nowrap">
                      <button
                        className="sm"
                        disabled={r.status === "Active" && lastActive}
                        title={r.status === "Active" && lastActive ? "Cannot disable the last active administrator" : undefined}
                        onClick={() => void toggleStatus(r)}
                      >
                        {r.status === "Active" ? "Disable" : "Enable"}
                      </button>
                      {isSelf && <span className="badge sm" style={{ marginLeft: 6 }}>you</span>}
                    </td>
                  </tr>
                );
              })}
              {rows.length === 0 && <tr><td colSpan={7} className="muted">No administrators.</td></tr>}
            </tbody>
          </table>
        </div>
      </div>

      {showCreate && (
        <CreateAdminModal
          onClose={() => setShowCreate(false)}
          onCreated={(name) => { setShowCreate(false); setNotice(`Administrator ${name} created. They must enrol MFA at first sign-in.`); void load(); }}
        />
      )}
    </div>
  );
}

function CreateAdminModal({ onClose, onCreated }: { onClose: () => void; onCreated: (userName: string) => void }) {
  const [userName, setUserName] = useState("");
  const [email, setEmail] = useState("");
  const [fullName, setFullName] = useState("");
  const [password, setPassword] = useState("");
  const [stepUpCode, setStepUpCode] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const res = await api.createAdmin({
        userName: userName.trim(), email: email.trim(), fullName: fullName.trim(),
        password, stepUpCode: stepUpCode.trim(),
      });
      onCreated(res.userName);
    } catch (err) {
      setError(err instanceof ApiException ? err.message : "Could not create the administrator.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" onMouseDown={(e) => { if (e.target === e.currentTarget) onClose(); }}>
      <div className="modal">
        <h2>New platform administrator</h2>
        <form onSubmit={submit} noValidate>
          <label className="block"><span>Username</span>
            <input value={userName} onChange={(e) => setUserName(e.target.value)} autoComplete="off" required autoFocus /></label>
          <label className="block"><span>Full name</span>
            <input value={fullName} onChange={(e) => setFullName(e.target.value)} autoComplete="off" /></label>
          <label className="block"><span>Email</span>
            <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="off" required /></label>
          <label className="block"><span>Temporary password</span>
            <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="new-password" required /></label>

          <div className="stepup-note">
            <strong>Step-up required.</strong> Creating an administrator is re-confirmed with your own current
            authenticator code.
          </div>
          <label className="block"><span>Your authenticator code</span>
            <input value={stepUpCode} onChange={(e) => setStepUpCode(e.target.value)} inputMode="numeric" autoComplete="one-time-code" placeholder="123456" required /></label>

          {error && <p className="error" role="alert" style={{ marginTop: 12 }}>{error}</p>}
          <div className="modal-actions">
            <button type="button" onClick={onClose}>Cancel</button>
            <button type="submit" className="primary" disabled={busy}>{busy ? "Creating…" : "Create administrator"}</button>
          </div>
        </form>
      </div>
    </div>
  );
}
