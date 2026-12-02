# Load testing

Two [k6](https://k6.io) scripts drive the exam-delivery hot path (three-factor login → start → autosave
loop → submit), the worst-case workload the platform must absorb during an exam window.

| Script | Executor | Purpose |
| --- | --- | --- |
| `exam_flow.js` | `per-vu-iterations` | Fixed-concurrency spike. Quick regression check on a dev box. |
| `exam_full_10k.js` | `ramping-vus` | Full-scale window: warm-up → steep ramp → plateau at peak → drain. |

## Prepare the cohort

Both scripts sign VU _i_ in as enrollment `C<i>` with the seeded load password. Create the matching rows first
via the ExamApi dev-seed endpoint (non-production only) or the stored procedure:

```bash
curl -X POST "$BASE/exam-api/v1/dev/seed-load?candidates=10000&questions=100"
```

## Full-scale run (provisioned infrastructure)

Point `BASE` at the ExamApi load balancer, not a single node. The stage durations should match the real exam
window; defaults give a ~27-minute profile peaking at 10,000 concurrent candidates.

```bash
BASE=https://exam.board.example VUS=10000 QUESTIONS=100 DURATION_SECONDS=1200 \
  k6 run tests/load/exam_full_10k.js
```

Tunables (env): `VUS` (peak), `WARMUP` / `RAMP` / `PLATEAU` / `DRAIN` (stage durations), `QUESTIONS`,
`SAVE_INTERVAL`, `DURATION_SECONDS` (per-candidate attempt length).

## Scaled rehearsal (single box)

Proves the script and thresholds; it is **not** a capacity result.

```bash
BASE=http://localhost:5100 VUS=300 DURATION_SECONDS=60 k6 run tests/load/exam_full_10k.js
```

## Pass/fail thresholds (from `docs/08-performance.md`)

- `iexam_autosave` p95 < 500 ms, p99 < 1000 ms — autosave is the dominant request.
- `iexam_login` / `iexam_start` p95 < 1500 ms, `iexam_submit` p95 < 2000 ms.
- `http_req_failed` rate < 1 %.
- `iexam_lost_acks` == 0 — an acknowledged autosave sequence must never regress (no lost answers).

A run that breaches any threshold exits non-zero, so it fails CI / a release gate. Archive the k6 summary under
`docs/load-test-reports/`.
