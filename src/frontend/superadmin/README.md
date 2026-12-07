# iExam — Super Admin (platform) console

A React + TypeScript (Vite) console for **platform administrators** — the operators who sit above every
tenant. It is a deliberately separate app from the staff/Board console: a separate backend surface
(`/api/console/*`), a separate cookie scheme (`__Host-iexam-console`), and a separate principal
(`PlatformAdmin`, stored outside the tenant-facing user directory). Two-factor authentication is **mandatory**.

## Sign-in (mandatory TOTP MFA)

1. **Password** → the server replies `mfa_required` (enrolled) or `mfa_setup_required` (first use); no session
   cookie is granted yet, only a short-lived data-protected ticket.
2. **Enrol** (first use) — reveal the Base32 setup key / `otpauth://` URI, add iExam to an authenticator app,
   and confirm with the first code. There are **no recovery codes**: lost-device recovery is by break-glass
   administrator only.
3. **Verify** (enrolled) — enter the 6-digit code; only then is the `__Host-iexam-console` cookie issued.

## Sections

- **Overview** — platform-wide counts (institutions active/suspended, administrators, examinations,
  students). The platform principal resolves as board scope, so figures span all tenants.
- **Administrators** — list, create, and enable/disable platform admins. Sensitive mutations are
  **re-confirmed with a live step-up TOTP** from the acting admin; the last active administrator cannot be
  disabled (no self-lockout).
- **Institutions** — platform-level suspend / reinstate / close of any institution, with an audited reason.
- **Audit** — the tamper-evident, append-only trail across all tenants, with one-click **chain integrity
  verification** (re-walks the per-day hash chain) and before/after + hash detail per entry.

Every mutation is written to the audit trail with `ActorType = Platform`.

## Develop

```bash
npm install
npm run dev        # http://localhost:5175, proxies /api → VITE_API_TARGET (default https://localhost:7099)
npm run build      # tsc -b && vite build
npm run typecheck
```

Build-time configuration: `VITE_BASE` (sub-path, e.g. `/superadmin/`), `VITE_API_TARGET` (dev proxy target),
`VITE_API_BASE` (defaults to `/api/console`).
