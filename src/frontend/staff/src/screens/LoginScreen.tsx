import { useState, type FormEvent } from "react";
import { ApiException } from "../api/client";
import { useSession } from "../auth/SessionContext";

export function LoginScreen() {
  const { login } = useSession();
  const [userName, setUserName] = useState("");
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      await login(userName.trim(), password);
    } catch (err) {
      setError(err instanceof ApiException ? err.message : "Sign-in failed.");
      setBusy(false);
    }
  }

  return (
    <div className="login-wrap">
      <section className="card narrow">
        <div className="logo big">iExam <span>Board Console</span></div>
        <p className="muted">Sign in with your staff account.</p>
        <form onSubmit={onSubmit} className="form" noValidate>
          <label>
            <span>Username</span>
            <input value={userName} onChange={(e) => setUserName(e.target.value)} autoComplete="username" required autoFocus />
          </label>
          <label>
            <span>Password</span>
            <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="current-password" required />
          </label>
          {error && <p className="error" role="alert">{error}</p>}
          <button type="submit" className="primary" disabled={busy}>{busy ? "Signing in…" : "Sign in"}</button>
        </form>
      </section>
    </div>
  );
}
