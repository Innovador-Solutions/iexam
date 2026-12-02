# ADR 0003 — One DbContext with schema-per-module (refines doc 02)

- Status: Accepted (Phase 2)
- Date: 2026-12-02

## Context
Doc 02 proposed a DbContext per module. In practice the cross-cutting guarantees — writing a business change,
its audit row and its outbox event in **one transaction** — are far simpler with a single context, and the
hardest performance path (autosave) bypasses EF entirely with Dapper + stored procedures.

## Decision
Use one `AppDbContext`. Each module still owns its entities and `IEntityTypeConfiguration` classes and its own
SQL schema (`sec`, `org`, `acad`, `qb`, `exam`, `reg`, `dlv`, `res`, `ntf`, `aud`, `cfg`); the context applies
all module configurations via a `ModelRegistry`. Module boundaries are enforced by namespaces, internal
configs, and (to be added) architecture tests, not by separate contexts. Hot delivery paths use Dapper.

## Consequences
+ Trivial transactional consistency for audit/outbox; one migrations history; simpler hosts.
+ Still schema-isolated and splittable later (a module's tables can move to their own context/database along
  the existing schema boundary).
− One context is a larger model; relies on discipline + tests to keep modules from referencing each other's
  entities. Tenant isolation does not weaken: query filters are applied centrally and RLS is per-table.
