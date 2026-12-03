import { useState } from "react";
import { ApiException, api } from "../api/client";
import type { StartResponse } from "../api/types";

const RULES = [
  "The timer starts the moment you press Start Exam and cannot be paused.",
  "Your answers save automatically. A “Saved” indicator confirms each answer reached the server.",
  "Do not turn off, refresh, or close your computer during the examination. If disconnected, sign in again and you will resume the same attempt with the same remaining time.",
  "The examination submits automatically when the time ends; you may also end it yourself.",
  "No external material, communication, or assistance is permitted. Attempts to leave the exam screen may be recorded.",
];

export function RulesScreen({ token, onStart }: { token: string; onStart: (attempt: StartResponse) => void }) {
  const [agreed, setAgreed] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function start() {
    setError(null);
    setBusy(true);
    try {
      const attempt = await api.start(token);
      onStart(attempt);
    } catch (err) {
      setError(err instanceof ApiException ? err.message : "Could not start the examination.");
      setBusy(false);
    }
  }

  return (
    <section className="card">
      <h1>Examination rules</h1>
      <p className="muted">Read carefully. The clock begins only when you press <strong>Start Exam</strong>.</p>
      <ol className="rules">
        {RULES.map((r, i) => (
          <li key={i}>{r}</li>
        ))}
      </ol>
      <label className="checkline">
        <input type="checkbox" checked={agreed} onChange={(e) => setAgreed(e.target.checked)} />
        <span>I have read and understood the rules above.</span>
      </label>
      {error && <p className="error" role="alert">{error}</p>}
      <button type="button" className="primary" disabled={!agreed || busy} onClick={start}>
        {busy ? "Starting…" : "Start Exam"}
      </button>
    </section>
  );
}
