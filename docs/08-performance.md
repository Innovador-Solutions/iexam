# 08 — 10,000-Concurrent-Candidate Performance Architecture & Load Testing

> Numbers below are **design estimates** to size the first load test. They become commitments only after the
> Phase 2 spike and Phase 10 tests on the target Azure infrastructure (brief §34: "do not claim").

## 1. Workload model (worst case: 10k start in the same sitting — Q-03)

| Phase | Volume | Peak rate (design) | Path & cost |
|-------|--------|--------------------|-------------|
| Login | 10,000 in 5 min (burst 2 min) | ~85 req/s | 1 indexed SELECT + HMAC (µs) + session INSERT. No PBKDF2 burst (R-11) |
| Start + paper fetch | 10,000 in 5 min | ~85 req/s | Attempt INSERT; paper = per-candidate slot list (1 range read) + snapshot content from cache |
| Autosave | 10k candidates, 1 batch / 15 s average; rush near the end | avg ~670 req/s, **design 3,000 req/s** | 1 stored-proc call, TVP batch upsert, 1 commit |
| Heartbeat | 1 / 60 s | ~170 req/s | Redis only |
| Submit | 10,000 within 60 s at deadline | ~170 req/s (design 500 req/s) | Conditional UPDATE + scoring in-process + result INSERTs + outbox |
| Auto-submit sweeper | up to 10k | batches of 500 / 15 s | Set-based UPDATE + scoring jobs |
| Result-card PDFs + messages | 10,000 | async, drained in ~10–15 min | Worker scale-out; email/WhatsApp provider rate limits dominate |
| Monitoring | ~50–200 staff viewers | push every 5 s | Aggregates from Redis counters; zero per-candidate queries |

## 2. Design techniques

1. **Separate ExamApi host** with its own autoscale (CPU > 60 % or RPS rules), pre-warmed before each sitting
   (scheduled scale-out 30 min before `WindowOpens`).
2. **No per-second DB calls**: client-side countdown from server deadline; heartbeat → Redis.
3. **Snapshot content cached** (one DB read per snapshot per instance; Redis as second tier).
4. **Pre-generated papers** (no CSPRNG/DB burst at start).
5. **Lean hot paths**: minimal APIs, `System.Text.Json` source generators, Dapper + stored procedure for
   autosave/submit, no EF change tracking on the delivery path, response compression (Brotli).
6. **Batch autosave** (debounce 800 ms) — fewer, larger, idempotent requests.
7. **Connection pooling** sized deliberately: e.g. 8 instances × Max Pool 100 = 800 < Azure SQL worker
   limit of the chosen SKU; short transactions only (< 10 ms target).
8. **Write-optimized tables**: narrow clustered keys `(AttemptId, SlotNo)`, no secondary indexes on
   `CandidateAnswer`, `OPTIMIZE_FOR_SEQUENTIAL_KEY` where append-heavy, monthly partitioning of
   `AnswerEvent` & `AuditLog`. (In-Memory OLTP kept as a fallback if tests show latch contention.)
9. **Async side effects** via outbox (PDF, notifications, history) — never on the request path.
10. **Static assets via Front Door CDN**; exam SPA ≤ 200 KB gzip; service worker caches the shell only.
11. **Aggregated monitoring**: state transitions `HINCRBY exam:{id}:counts`; a 5 s timer per hub group pushes
    one snapshot to staff via Azure SignalR Service; SQL reconciliation every 60 s.
12. **Back-pressure**: rate limiter queue on ExamApi, client retry with jitter → no thundering herd after an
    outage (reconnect storms are spread with randomized 0–10 s delay).

## 3. Initial capacity sizing (to validate)

| Component | Exam-day size (initial) | Normal days |
|-----------|-------------------------|-------------|
| ExamApi | Azure Container Apps, 6–10 replicas × 2 vCPU / 4 GB (min 4 during sittings) | 1–2 |
| Api (staff) | 2–4 × 2 vCPU | 2 |
| Worker | 2–6 × 2 vCPU (scale on Hangfire queue length) | 1 |
| Azure SQL | Business Critical Gen5/Premium-series **16 vCores**, zone-redundant (scale-up scheduled before exam days; ~8 vCores otherwise) | 8 vCores |
| Redis | Premium P2 (or Enterprise E10), zone-redundant | P1 |
| SignalR | Azure SignalR Standard, 1–2 units | 1 |

## 4. Load testing plan (k6)

Scripts in `/tests/load` (built in Phase 2 spike, finalized Phase 10). Test data seeder creates 10–15k
students, registrations, credentials, attendance, pre-generated papers in an isolated environment.

| Scenario | Shape | Pass criteria |
|----------|-------|---------------|
| A Login | ramp 0 → 10k VUs over 5 min, 2-min burst variant | P95 < 1 s, errors < 0.1 % |
| B Start | 10k starts over 5 min | P95 < 1 s; 0 duplicate attempts |
| C Autosave | 10k VUs, 1 batch / 10–15 s for 60 min + 5-min rush at 3× rate | P95 < 500 ms (stretch 300 ms), errors < 0.1 % |
| D Submit storm | 10k submit within 60 s; 20 % send duplicate retries | 0 duplicate submissions/results; P95 < 2 s |
| E Scoring | 10k auto-submits by sweeper | all scored within 3 min; results reconciled 100 % correct vs offline oracle |
| F Reconnect | drop all VUs 60 s, reconnect within 10 s window | P95 < 1 s after 60 s; answers intact |
| G Soak | 4 h at 10k | no memory growth / pool exhaustion |
| H Chaos | kill ExamApi replica; Redis failover; SQL failover during C | no ACKed answer lost; recovery < 60 s |

**Correctness oracle**: each VU records every ACKed `(attempt, slot, seq, selection)`; after the run a
reconciliation job compares with `CandidateAnswer` → must be 100 % (NFR-REL-01), and recomputes every score
independently.

Measured: RPS, avg/P95/P99 latency, error rate, CPU/memory per replica, SQL CPU/log write/IO/workers/locks/
waits (Query Store), DB connections, Redis CPU/ops/memory, Hangfire queue backlog, outbox lag.

Load generators: k6 on 5–10 Azure Container Instances (≈ 1–2k VUs each), results to Azure Monitor/Grafana.
Report template produced per run and stored in `/docs/load-test-reports/`.
