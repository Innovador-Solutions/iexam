# Phase 2 exam-engine spike — load & correctness report

Early validation (brief §34 "do not claim scalability without load testing"; roadmap R-19) of the
exam-delivery hot path — login → start → batched autosave → submit → score — against the **real** schema and
stored procedures.

## Environment (this run)

| | |
|---|---|
| Host | single dev container, **4 vCPU / 16 GB**, SQL Server 2022 in a sibling container on the same box |
| Build | ASP.NET Core 10 ExamApi (Release), Dapper + stored procedures, EF-generated schema |
| Tool | k6 v0.54, `per-vu-iterations` (one candidate = one full attempt) |
| Data | 2,000 pre-generated candidate papers × 60 questions |

> This is a **small shared box**, not provisioned infrastructure. It validates correctness and the shape of
> the hot path; the 10,000-concurrent target is to be re-measured on the Azure sizing in `docs/08`. Numbers
> here are a floor, not the ceiling.

## Result — 800 concurrent candidates, 30 s autosave loop

| Metric | avg | p95 | p99 | Target (autosave) | 
|--------|-----|-----|-----|--------|
| Autosave | 44 ms | **60 ms** | 943 ms* | p95 < 500 ms ✓ |
| Login | 169 ms | 337 ms | 373 ms | p95 < 1 s ✓ |
| Start | 382 ms | 515 ms | 572 ms | p95 < 1 s ✓ |
| Submit | 18 ms | 31 ms | 36 ms | — |

- **checks: 100.00%** (25,634 / 25,634), **http_req_failed: 0.00%**, **lost ACKs: 0**.
- \*The autosave p99 tail is the initial login/start thundering herd (800 simultaneous starts contending on
  the one-in-progress index + a 250 connection pool on 4 vCPU); steady-state autosave sits at ~44 ms.

## Correctness reconciliation (post-run SQL)

| Check | Result |
|-------|--------|
| Attempts total / scored | 800 / 800 |
| AttemptScores rows / distinct attempts | 800 / 800 |
| **Duplicate results** | **0** |
| Attempts left in progress | 0 |
| Answers persisted | 37,207 |
| ClientSeq violations | 0 |

This demonstrates the Phase-1 guarantees on the real objects: **no acknowledged answer lost**, **no duplicate
submission/result** (idempotent `usp_SubmitAttempt`), server-authoritative deadline, and one-in-progress-attempt
enforced by a filtered unique index.

## Behaviours verified functionally

- Three-factor login rejects wrong credentials with a generic 401 (no account enumeration).
- `start` after submit → 409 `attempt.already_attempted`; unauthenticated calls → 401.
- Resubmit is idempotent: identical score, `alreadyFinal` flips true, no second result row.
- Paper payload contains **no** answer-key field (`item` keys: slotNo, type, optionCount, optionOrder,
  subjectId) — verified by response inspection and enforced long-term by an architecture test.

## Issues found & fixed during the spike

| Finding | Fix |
|---------|-----|
| Filtered-index tables need `QUOTED_IDENTIFIER ON` at proc-create and DML time | Procs created via SqlClient (QI ON); documented `sqlcmd -I` for manual runs |
| Enum `Outcome` column is `int` but proc returned `tinyint` → Dapper mismatch | Cast winner path to `int`; DTO `int` (Phase 8 maps enums to tinyint globally) |
| Timestamps returned as `datetime2` didn't bind to `DateTimeOffset` DTOs | Procs use `datetimeoffset` for UTC values |
| 1:1 key `AttemptScore.AttemptId` defaulted to identity | `ValueGeneratedNever()` |

## Next (Phase 10 full test, on Azure sizing)

Scenarios A–H in `docs/08` at 10k: ramping-vus login storm, start storm, 60-min autosave soak, submit storm
with duplicate retries, sweeper auto-submit, reconnect storm, 4-h soak, chaos (replica/Redis/SQL failover),
each with the correctness oracle reconciliation shown above. Run from distributed k6 generators.

## Reproduce

```bash
docker compose up -d sqlserver redis
# apply schema + procs + seed
ConnectionStrings__Default="Server=localhost,11433;Database=iexam;User Id=sa;Password=...;TrustServerCertificate=True" \
  dotnet run --project src/backend/Hosts/iExam.Hosts.Migrator -c Release
# run ExamApi (AllowDevSeed=true), then:
curl -X POST "http://localhost:5100/exam-api/v1/dev/seed-load?candidates=2000&questions=60"
BASE=http://localhost:5100 VUS=800 DURATION_SECONDS=30 QUESTIONS=60 k6 run tests/load/exam_flow.js
```
