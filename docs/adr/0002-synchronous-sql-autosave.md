# ADR 0002 — Autosave writes synchronously to SQL; ACK after commit

- Status: Proposed (Phase 1)
- Date: 2026-12-01

## Context
"No acknowledged answer may be lost" (§23, §48.21). Options considered:
1. Write-behind via Redis (fast, but an ACK before durable SQL commit can be lost on Redis failure).
2. Message queue then consumer (durable, but adds latency and ordering complexity; ACK semantics fuzzy).
3. Direct SQL upsert via stored procedure, ACK after commit.

## Decision
Option 3, using a batched TVP upsert guarded by a monotonic `ClientSeq`, on Azure SQL Business Critical
(local SSD, synchronous zone replicas). The client keeps an IndexedDB journal until ACK. Answer history is
written asynchronously and is non-authoritative.

## Consequences
+ Durability is simple to reason about and to verify (reconciliation in load tests).
− SQL is on the hot path; requires the Phase 2 spike to validate about 3k req/s. Fallbacks: In-Memory OLTP
  table with durable schema, SKU scale-up, or longer debounce.
