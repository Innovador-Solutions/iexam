# iExam — Candidate exam client

A React + TypeScript (Vite) single-page app for the candidate exam-taking flow. It talks only to the
**ExamApi** host (`/exam-api/v1`), the lean candidate-facing surface.

## Flow

1. **Sign-in** — four factors (examination code + enrollment number + CNIC/B-Form + exam password),
   `POST /real/auth/login`.
2. **Rules** — mandatory rules screen; the clock starts only on **Start Exam** (`POST /real/attempt/start`).
3. **Exam engine** (`src/state/useExam.ts`) —
   - loads the paper (`GET /attempt/{id}/paper`) with stems + options (never answer keys),
   - renders options in the per-candidate display order and builds the **canonical** selection mask the
     server scores against,
   - **autosaves** every change (debounced, `PUT /attempt/{id}/answers`) with a monotonic `clientSeq` and an
     ACK indicator; failed saves are retried,
   - runs a **server-authoritative timer** synced via `POST /attempt/{id}/heartbeat` (picks up extensions and
     detects a server-side auto-submit); auto-submits at zero,
   - question palette with answered / marked-for-review / unanswered states.
4. **Submit** — `POST /real/attempt/{id}/submit`; shows the released result (immediate-release exams) or an
   acknowledgement that the result will be released by the Board (held exams).

On reconnect the candidate signs in again and resumes the **same** attempt with the same remaining time —
the server owns the deadline and the saved answers.

## Develop

```bash
npm install
# Point at a running ExamApi (default http://localhost:5100):
VITE_EXAM_API_TARGET=http://localhost:5100 npm run dev
```

`/exam-api` is proxied to the ExamApi in dev (see `vite.config.ts`). In production the SPA is served behind the
same gateway, so the relative `/exam-api/v1` base works unchanged. Override it with `VITE_EXAM_API_BASE`.

## Build & check

```bash
npm run build      # tsc -b (strict) + vite production build -> dist/
npm run typecheck  # types only
```

## Notes

- `npm audit` reports a **moderate, dev-server-only** esbuild advisory (GHSA-67mh-4wv8-2f99) via Vite 5. It
  affects `vite dev` on a developer's machine, **not** the production bundle (esbuild is not shipped to the
  browser). Pinned to the latest Vite 5.x; revisit when upgrading to Vite 7.
- No answer-correctness ever reaches the client — the paper contract carries option text + canonical index
  only, enforced by the backend answer-key-leak test.
