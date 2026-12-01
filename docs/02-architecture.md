# 02 — System Architecture

## 1. Style: modular monolith, three hosts

One solution, one database, strict module boundaries. Each module owns its SQL schema, its EF Core
`DbContext`, its application services and public contracts. Modules talk via in-process interfaces
(synchronous queries) and **domain events through the transactional outbox** (asynchronous side effects).
The same modules are composed into three independently scalable hosts:

```mermaid
flowchart LR
  subgraph Clients
    C1[Console SPA<br/>console.iexam.*]
    C2[Portal SPA<br/>Board / Institution / Controller]
    C3[Exam SPA<br/>exam.iexam.*]
    C4[Scanner view<br/>tablet / phone]
  end
  FD[Azure Front Door + WAF<br/>CDN for static SPA assets]
  C1 & C2 & C3 & C4 --> FD
  FD -->|/api/*| API[iExam.Api<br/>staff & tenant APIs<br/>SignalR monitoring hub]
  FD -->|/exam-api/*| EXAM[iExam.ExamApi<br/>lean candidate delivery]
  API & EXAM --> SQL[(Azure SQL<br/>iexam)]
  API & EXAM --> REDIS[(Redis<br/>cache, sessions, counters)]
  API & EXAM --> BLOB[(Blob Storage<br/>photos, images, PDFs)]
  WORKER[iExam.Worker<br/>Hangfire jobs, outbox dispatcher] --> SQL
  WORKER --> JOBS[(Azure SQL<br/>iexam_jobs)]
  WORKER --> BLOB
  WORKER --> MAIL[Email provider<br/>ACS / SMTP]
  WORKER --> WA[WhatsApp<br/>Meta Cloud API]
  API & EXAM & WORKER --> KV[Key Vault<br/>pepper, keys, secrets]
  API & EXAM & WORKER --> OTEL[App Insights / Log Analytics<br/>OpenTelemetry]
```

**Why the ExamApi is a separate host:** the candidate path is the only path that must absorb 10k concurrent
users. It loads only the Delivery/Results modules, uses lean endpoints (minimal APIs, source-generated JSON,
Dapper/compiled queries on hot paths), has its own autoscale rules, and cannot be starved by a large
report export on the staff API.

## 2. Modules

| Module | Schema | Responsibilities | Hosts |
|--------|--------|------------------|-------|
| Identity | `sec` | Users, platform admins, credentials, MFA, sessions, roles, permissions, scopes | Api, ExamApi (candidate auth only) |
| Organization | `org` | Board profile, institutions, campuses, exam centers | Api |
| Academic | `acad` | Courses, versions, semesters, subjects, mappings | Api |
| QuestionBank | `qb` | Questions, options, topics, tags, versions, imports | Api, Worker |
| Examinations | `exam` | Exam papers, versions, rules, approvals, snapshots, schedules, sittings | Api, Worker |
| Registration | `reg` | Students, photos, exam registrations, approvals, credentials, admit cards, QR, attendance | Api, Worker |
| Delivery | `dlv` | Attempts, candidate papers, answers, sessions, incidents, time extensions | ExamApi, Worker, Api (read) |
| Results | `res` | Scoring, results, subject results, grade bands, result cards, release | ExamApi, Worker, Api |
| Notifications | `ntf` | Templates, outbound messages, delivery attempts | Worker, Api |
| Reporting | (read models) | Dashboards, exports | Api, Worker |
| Audit | `aud` | Append-only audit log | all |
| Configuration | `cfg` | System/tenant settings, feature flags | all |
| SharedKernel | — | Result types, clock, IDs, tenant context, outbox, errors | all |

## 3. Solution layout (created in Phase 2)

```
/src
  /backend
    iExam.sln
    /BuildingBlocks/iExam.SharedKernel
    /BuildingBlocks/iExam.Infrastructure       (EF base, outbox, RLS interceptor, blob, redis, Key Vault)
    /Modules/iExam.Modules.<Module>            (Domain, Application, Persistence, Endpoints per module)
    /Hosts/iExam.Api
    /Hosts/iExam.ExamApi
    /Hosts/iExam.Worker
    /Hosts/iExam.Migrator                      (applies EF migrations + RLS/SQL scripts; run by CI/CD)
  /frontend   (pnpm workspace)
    /apps/console   /apps/portal   /apps/exam
    /packages/ui    /packages/api-client (generated)   /packages/auth
/tests
  /unit  /integration (Testcontainers SQL Server + Redis)  /architecture  /security  /e2e (Playwright)  /load (k6)
/deploy
  /bicep  /docker  /github-actions
/docs
```

## 4. Technology choices

| Concern | Choice | Notes |
|---------|--------|-------|
| Runtime | .NET 10 LTS, ASP.NET Core minimal APIs + endpoint groups | API versioning via `Asp.Versioning` (URL segment `/api/v1`) |
| ORM | EF Core 10 (+ Dapper for 3–4 hot paths) | Compiled queries, `ExecuteUpdate`, `SqlBulkCopy` for paper generation & imports |
| Identity | ASP.NET Core Identity (staff), custom candidate exam auth, separate PlatformAdmin store | TOTP MFA + optional FIDO2/passkeys for Super Admin |
| Authorization | Policy-based, custom `IAuthorizationHandler` evaluating permission + scope | Permissions cached in Redis per user, version-stamped |
| Validation | FluentValidation | Same rules reused by Excel import |
| Caching | Redis (Azure Cache for Redis Premium/Enterprise) + `HybridCache` | Paper content, permission sets, sessions, counters |
| Jobs | Hangfire (SQL storage in separate DB) | Paper generation, PDF, notifications, exports, sweepers |
| Messaging | Transactional outbox (`cfg.OutboxMessages`) → Hangfire | Swap-in Azure Service Bus later without domain changes |
| Real-time | SignalR (Azure SignalR Service in prod) | Staff monitoring only |
| Files | `IFileStore` → Azure Blob (prod) / Azurite or MinIO (dev/on-prem) | SAS / pre-signed short-lived URLs |
| PDF / Excel / QR | QuestPDF / ClosedXML / QRCoder | |
| Email | `IEmailSender` → Azure Communication Services or SMTP | Provider configured in settings, secrets in Key Vault |
| WhatsApp | `IWhatsAppSender` → Meta WhatsApp Cloud API (template messages) | Webhook for delivery status |
| Observability | OpenTelemetry → Azure Monitor; Serilog structured logs | Health checks `/health/live`, `/health/ready` |
| API docs | `Microsoft.AspNetCore.OpenApi` + Scalar | Client generated with `openapi-typescript` |
| Frontend | React 19, TypeScript, Vite, MUI, TanStack Query/Router, RHF + Zod, i18next (future Urdu UI) | Exam app: minimal deps, Workbox service worker |
| Testing | xUnit v3, Shouldly, Testcontainers, NetArchTest, Playwright, k6 | |
| CI/CD | GitHub Actions → Azure Container Registry → Azure Container Apps | Bicep IaC |

## 5. Key cross-cutting patterns

- **Tenant context** resolved from authenticated principal only (never from request body/route) — doc 04.
- **Outbox**: state change + event row committed in one transaction; Worker dispatches with retries;
  handlers idempotent (dedupe on `MessageId`).
- **Idempotency keys** on mutating candidate endpoints and critical admin actions
  (`Idempotency-Key` header, stored 24 h in `cfg.IdempotencyKeys`).
- **Optimistic concurrency** (`rowversion`) on all aggregate roots.
- **Clock abstraction** (`TimeProvider`) — timer & window logic fully unit-testable.
- **Consistent errors**: RFC 9457 Problem Details with stable `errorCode`.
- **Architecture tests** forbid cross-module references to internals and forbid answer-key types in ExamApi DTOs.

## 6. Portals and routing

| Portal | Host | Auth scheme | Audience |
|--------|------|-------------|----------|
| Console | `console.<domain>` (optional IP allowlist at Front Door) | `PlatformAdmin` cookie | Super Admins |
| Portal | `portal.<domain>` | `Staff` cookie | Board, Controller, Institution users; menus generated from permissions |
| Student | `portal.<domain>/student` | `Student` cookie (OTP — Q-02) | Students |
| Exam | `exam.<domain>` | `ExamSession` cookie | Candidates at centers |
