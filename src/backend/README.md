# iExam backend (Phase 2 foundation)

ASP.NET Core 10 **modular monolith** composed into three hosts (staff API, candidate ExamApi, Worker) plus a
Migrator, on SQL Server. See the design pack in [`/docs`](../../docs/README.md).

## Prerequisites

- .NET SDK 10
- Docker (for the local SQL Server / Redis / Azurite / Mailpit stack)
- `k6` (optional, for the load test)

## Projects

```
BuildingBlocks/
  iExam.SharedKernel        Result/Error, tenant context, clock, aggregate + domain-event base
  iExam.Infrastructure      AppDbContext (schema-per-module), interceptors (audit+outbox, RLS session),
                            ASP.NET Identity (+ separate PlatformAdmins), audit hash chain, outbox/settings
  iExam.Web                 HTTP-scoped tenant/execution context, Problem Details mapping
Modules/
  iExam.Modules.Identity    permission catalogue, roles, scoped assignments, authorization, seeder
  iExam.Modules.Organization institutions, campuses, reusable venues
  iExam.Modules.Delivery    dlv schema + Dapper hot path (start/autosave/submit/sweep), exam credential crypto
Hosts/
  iExam.Hosts.Migrator      applies EF migration + SQL scripts (RLS, procs) + seeds
  iExam.Hosts.Api           staff/tenant API (cookie auth, permission policies, tenant isolation, audit)
  iExam.Hosts.ExamApi       candidate delivery endpoints (lean, Dapper)
  iExam.Hosts.Worker        outbox dispatcher + auto-submit sweeper + Hangfire
tests/
  iExam.Tests.Unit          security + answer-key-leak guards
sql/                        0100_rls, 0200_delivery_procs, 0300_seed_load
```

## Run it locally

```bash
# 1. Infrastructure
docker compose up -d sqlserver redis          # from the repo root

export CONN="Server=localhost,11433;Database=iexam;User Id=sa;Password=Your_strong_Pass123;TrustServerCertificate=True;Encrypt=True"

# 2. Create schema + RLS + procedures + seed roles/admins
cd src/backend
ConnectionStrings__Default="$CONN" \
  Seed__BoardAdmin__Password='Board#Admin123!' Seed__SuperAdmin__Password='Super#Admin123!' \
  dotnet run --project Hosts/iExam.Hosts.Migrator -c Release

# 3. Staff API (Scalar API reference at /scalar/v1)
ConnectionStrings__Default="$CONN" ASPNETCORE_URLS=http://localhost:5200 \
  dotnet run --project Hosts/iExam.Hosts.Api -c Release

# 4. Candidate ExamApi (dev-seed endpoint enabled in Development)
ConnectionStrings__Default="$CONN" ASPNETCORE_URLS=http://localhost:5100 ASPNETCORE_ENVIRONMENT=Development \
  dotnet run --project Hosts/iExam.Hosts.ExamApi -c Release

# 5. Worker (outbox + auto-submit sweeper)
ConnectionStrings__Default="$CONN" ASPNETCORE_URLS=http://localhost:5300 \
  dotnet run --project Hosts/iExam.Hosts.Worker -c Release
```

Seeded accounts (dev passwords from the env above): staff `boardadmin`, Super Admin `superadmin`.

## Load test (exam-engine spike)

```bash
curl -X POST "http://localhost:5100/exam-api/v1/dev/seed-load?candidates=2000&questions=60"
BASE=http://localhost:5100 VUS=800 DURATION_SECONDS=30 QUESTIONS=60 k6 run ../../tests/load/exam_flow.js
```

Results & method: [`docs/load-test-reports/phase2-spike.md`](../../docs/load-test-reports/phase2-spike.md).

## Conventions

- Internal `BIGINT` keys; APIs expose random `PublicId` (GUID v7) only.
- Tenant isolation: authorization scopes + EF global query filters + SQL Row-Level Security (3 layers).
- All timestamps stored UTC (`datetimeoffset`); display in Asia/Karachi.
- Secrets come from configuration/Key Vault — never hard-coded. The dev pepper/keys in `appsettings.json`
  are for local use only and must be overridden everywhere else.
- Migrations live in the Migrator project; regenerate with
  `dotnet ef migrations add <Name> --project Hosts/iExam.Hosts.Migrator --startup-project Hosts/iExam.Hosts.Migrator`.
- Manual `sqlcmd` against this DB must pass `-I` (QUOTED_IDENTIFIER ON) because of filtered indexes.
