# iExam — Staff / Board console

A React + TypeScript (Vite) console for Board and institution staff. It talks to the **Api** host
(`/api/v1`) using the staff cookie session, and gates every section and action by the caller's permissions
(from `/auth/me`).

## Sections (v1)

- **Dashboard** (`monitoring.view`) — system-health tiles (outbox / notification / scoring backlogs) and a
  live-exam board (per-examination attempt progress), auto-refreshing every 10s.
- **Examinations** (`reports.view`) — list all examinations → select one to see its **results summary**
  (pass / fail / absent / withheld / released / pending, averages, grade distribution) and, where permitted,
  **release all pending results** (`results.release`) and **export CSV** (`results.export`).
- **Audit** (`audit.view`) — filterable append-only audit trail; row detail (before/after change, hash chain)
  is a separate, more tightly scoped view behind `audit.view-override-detail` — matching the open-and-audited
  override model (the Board always sees *that* a change occurred; who sees the detail is permissioned).

## Develop

```bash
npm install
# Point at a running Api host:
VITE_API_TARGET=https://localhost:7099 npm run dev
```

The staff session cookie is `__Host-…`, `Secure`, `SameSite=Strict`, so **the dev Api must be served over
HTTPS** for a live login (or relax the cookie's Secure policy for local dev). The Vite proxy forwards `/api`
with `changeOrigin` + `secure:false`.

## Build & check

```bash
npm run build      # tsc -b (strict) + vite production build -> dist/
npm run typecheck
```

## Notes

- Same dev-server-only esbuild advisory as the candidate app (Vite 5); not shipped to the browser.
- Not yet built here (follow-ups): question-bank authoring, paper approval, scheduling, registrations &
  enrollment screens, per-result release/withhold (needs a results-list endpoint), and charts.
