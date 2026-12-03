import { useState, type FormEvent } from "react";
import { ApiException, api } from "../api/client";

export function LoginScreen({ onAuthenticated }: { onAuthenticated: (token: string) => void }) {
  const [examCode, setExamCode] = useState("");
  const [enrollmentNo, setEnrollmentNo] = useState("");
  const [cnic, setCnic] = useState("");
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      const res = await api.login({ examCode: examCode.trim(), enrollmentNo: enrollmentNo.trim(), cnic: cnic.trim(), password });
      onAuthenticated(res.token);
    } catch (err) {
      setError(err instanceof ApiException ? err.message : "Sign-in failed. Please try again.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="card narrow">
      <h1>Candidate sign-in</h1>
      <p className="muted">Enter your examination credentials exactly as issued on your admit card.</p>
      <form onSubmit={onSubmit} className="form" noValidate>
        <label>
          <span>Examination code</span>
          <input value={examCode} onChange={(e) => setExamCode(e.target.value)} autoComplete="off" required autoFocus />
        </label>
        <label>
          <span>Enrollment number</span>
          <input value={enrollmentNo} onChange={(e) => setEnrollmentNo(e.target.value)} autoComplete="off" required />
        </label>
        <label>
          <span>CNIC / B-Form (no dashes)</span>
          <input value={cnic} onChange={(e) => setCnic(e.target.value)} inputMode="numeric" autoComplete="off" required />
        </label>
        <label>
          <span>Exam password</span>
          <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="off" required />
        </label>
        {error && <p className="error" role="alert">{error}</p>}
        <button type="submit" className="primary" disabled={busy}>
          {busy ? "Signing in…" : "Sign in"}
        </button>
      </form>
    </section>
  );
}
