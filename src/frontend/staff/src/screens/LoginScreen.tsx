import { useState, type FormEvent } from "react";
import { ApiException, api } from "../api/client";
import { useSession } from "../auth/SessionContext";

type Step =
  | { kind: "password" }
  | { kind: "verify"; ticket: string }
  | { kind: "setup"; ticket: string; sharedKey: string; authenticatorUri: string }
  | { kind: "recovery"; codes: string[] };

export function LoginScreen() {
  const { login, refresh } = useSession();
  const [userName, setUserName] = useState("");
  const [password, setPassword] = useState("");
  const [step, setStep] = useState<Step>({ kind: "password" });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function fail(err: unknown, fallback: string) {
    setError(err instanceof ApiException ? err.message : fallback);
    setBusy(false);
  }

  async function onPassword(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      const res = await login(userName.trim(), password);
      if (res.status === "ok") return; // session established; App swaps in
      if (res.status === "mfa_required") {
        setStep({ kind: "verify", ticket: res.ticket! });
        setBusy(false);
      } else {
        // First-time enrolment: fetch the shared key for the authenticator app.
        const setup = await api.mfaSetup(res.ticket!);
        setStep({ kind: "setup", ticket: setup.ticket, sharedKey: setup.sharedKey, authenticatorUri: setup.authenticatorUri });
        setBusy(false);
      }
    } catch (err) {
      fail(err, "Sign-in failed.");
    }
  }

  return (
    <div className="login-wrap">
      <section className="card narrow">
        <div className="logo big">iExam <span>Board Console</span></div>

        {step.kind === "password" && (
          <>
            <p className="muted">Sign in with your staff account.</p>
            <form onSubmit={onPassword} className="form" noValidate>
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
          </>
        )}

        {step.kind === "verify" && (
          <VerifyStep ticket={step.ticket} busy={busy} setBusy={setBusy} error={error} onError={fail}
            onVerified={() => void refresh()} onCancel={() => { setStep({ kind: "password" }); setError(null); }} />
        )}

        {step.kind === "setup" && (
          <SetupStep ticket={step.ticket} sharedKey={step.sharedKey} authenticatorUri={step.authenticatorUri}
            busy={busy} setBusy={setBusy} error={error} onError={fail}
            onEnabled={(codes) => { setError(null); setStep({ kind: "recovery", codes }); }}
            onCancel={() => { setStep({ kind: "password" }); setError(null); }} />
        )}

        {step.kind === "recovery" && (
          <RecoveryStep codes={step.codes} onContinue={() => void refresh()} />
        )}
      </section>
    </div>
  );
}

function VerifyStep(props: {
  ticket: string; busy: boolean; setBusy: (b: boolean) => void; error: string | null;
  onError: (e: unknown, f: string) => void; onVerified: () => void; onCancel: () => void;
}) {
  const [code, setCode] = useState("");
  async function submit(e: FormEvent) {
    e.preventDefault();
    props.setBusy(true);
    try {
      await api.mfaVerify(props.ticket, code.trim());
      props.onVerified();
    } catch (err) {
      props.onError(err, "Verification failed.");
    }
  }
  return (
    <>
      <p className="muted">Enter the 6-digit code from your authenticator app, or a recovery code.</p>
      <form onSubmit={submit} className="form" noValidate>
        <label>
          <span>Authentication code</span>
          <input value={code} onChange={(e) => setCode(e.target.value)} inputMode="text" autoComplete="one-time-code" autoFocus placeholder="123456" />
        </label>
        {props.error && <p className="error" role="alert">{props.error}</p>}
        <button type="submit" className="primary" disabled={props.busy}>{props.busy ? "Verifying…" : "Verify"}</button>
        <button type="button" className="link" onClick={props.onCancel}>Back</button>
      </form>
    </>
  );
}

function SetupStep(props: {
  ticket: string; sharedKey: string; authenticatorUri: string; busy: boolean; setBusy: (b: boolean) => void;
  error: string | null; onError: (e: unknown, f: string) => void; onEnabled: (codes: string[]) => void; onCancel: () => void;
}) {
  const [code, setCode] = useState("");
  async function submit(e: FormEvent) {
    e.preventDefault();
    props.setBusy(true);
    try {
      const res = await api.mfaEnable(props.ticket, code.trim());
      props.onEnabled(res.recoveryCodes);
    } catch (err) {
      props.onError(err, "Could not enable two-factor authentication.");
    }
  }
  return (
    <>
      <p className="muted">Your account requires two-factor authentication. Add iExam to an authenticator app (Google Authenticator, Microsoft Authenticator, Authy…), then enter the code it shows.</p>
      <div className="mfa-key">
        <span className="mfa-key-label">Setup key</span>
        <code className="secret">{props.sharedKey}</code>
        <button type="button" className="sm" onClick={() => void navigator.clipboard?.writeText(props.sharedKey.replace(/\s/g, ""))}>Copy</button>
      </div>
      <p className="muted small">Enter this key manually in your app (type: time-based), or open <code className="break">{props.authenticatorUri}</code>.</p>
      <form onSubmit={submit} className="form" noValidate>
        <label>
          <span>Code from app</span>
          <input value={code} onChange={(e) => setCode(e.target.value)} inputMode="numeric" autoComplete="one-time-code" autoFocus placeholder="123456" />
        </label>
        {props.error && <p className="error" role="alert">{props.error}</p>}
        <button type="submit" className="primary" disabled={props.busy}>{props.busy ? "Enabling…" : "Enable & sign in"}</button>
        <button type="button" className="link" onClick={props.onCancel}>Back</button>
      </form>
    </>
  );
}

function RecoveryStep({ codes, onContinue }: { codes: string[]; onContinue: () => void }) {
  return (
    <>
      <p className="muted">Two-factor authentication is on. Save these recovery codes somewhere safe — each can be used once if you lose your authenticator.</p>
      <div className="recovery-codes">
        {codes.map((c) => <code key={c}>{c}</code>)}
      </div>
      <button type="button" className="sm" onClick={() => void navigator.clipboard?.writeText(codes.join("\n"))}>Copy all</button>
      <button type="button" className="primary" style={{ marginTop: 12 }} onClick={onContinue}>I've saved them — continue</button>
    </>
  );
}
