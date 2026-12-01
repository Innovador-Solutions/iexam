# ADR 0001 — Modular monolith with three deployable hosts

- Status: Proposed (Phase 1)
- Date: 2026-12-01

## Context
The brief asks for 25 functional modules and no unnecessary microservices (§3). Only the candidate path has
extreme concurrency (10k). Staff workloads (reports, imports, PDFs) are bursty and must not degrade it.

## Decision
A single codebase organized as modules (own schema, DbContext, contracts), composed into three hosts:
`iExam.Api` (staff/tenant), `iExam.ExamApi` (candidate delivery) and `iExam.Worker` (background jobs). Cross-module
side effects use a transactional outbox. Architecture tests enforce boundaries.

## Consequences
+ Independent scaling and fault isolation of exam delivery; simple transactions; one deployment pipeline.
+ Modules can later be extracted into services along existing boundaries.
− Requires discipline (enforced by tests) to prevent coupling; one shared database is a scaling ceiling,
  mitigated by schema-per-module and read models.
