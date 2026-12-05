# iExam — deployment runbook

Deploys the whole platform to **https://iexam.osquare.solutions** on a single Docker host. Everything is
containerised; your team only needs a Linux server, DNS, and this folder.

## What runs

```
                         ┌───────────────────────── iexam.osquare.solutions (HTTPS) ─────────────────────────┐
  Browser ── 443 ──►  web (Caddy)  ├─ /                 → candidate exam SPA  (static)
                                    ├─ /console/*        → Board console SPA   (static)
                                    ├─ /api/*            → api      (staff API, cookie auth)
                                    └─ /exam-api/*       → examapi  (candidate API)
                                   worker (background: scoring, cards, notifications, sweeper)  ─┐
                                   migrator (one-shot: schema + RLS + seed)                       ├─► sqlserver
                                                                                                  ┘   + files volume
```

Caddy obtains and renews a Let's Encrypt certificate for the domain automatically.

## Prerequisites

- A Linux host (2+ vCPU, **8 GB+ RAM** — SQL Server needs ~2 GB), with **Docker Engine 24+** and the
  **Docker Compose v2** plugin.
- **DNS**: an `A` (and `AAAA` if you have IPv6) record for `iexam.osquare.solutions` pointing at the host's
  public IP. TLS issuance fails until this resolves.
- Inbound **ports 80 and 443** open to the internet (80 is required for the ACME HTTP challenge).
- The repository checked out on the host (or just this `deploy/` folder plus the repo it builds from).

## Steps

```bash
# 1. Get the code on the server
git clone https://github.com/Innovador-Solutions/iexam.git
cd iexam/deploy

# 2. Create the environment file and fill in EVERY value
cp .env.example .env
# Generate strong secrets (run once per secret, paste into .env):
openssl rand -base64 48
# Set at minimum in .env:
#   SQL_SA_PASSWORD + ConnectionStrings__Default (same password)
#   Seed__BoardAdmin__Email / __Password, Seed__SuperAdmin__Email / __Password
#   ExamSecurity__*, ExamCredential__*, Pii__*   (random, >= 32 chars; identical across services — this file is shared)

# 3. Build and start everything
docker compose -f docker-compose.prod.yml up -d --build

# 4. Watch the one-shot migrator finish (creates schema, RLS, procedures, seeds roles + admins)
docker compose -f docker-compose.prod.yml logs -f migrator
#   wait for: "Migration + seed complete." then it exits 0

# 5. Check the services are healthy
docker compose -f docker-compose.prod.yml ps
curl -fsS https://iexam.osquare.solutions/api/v1/../../health/live   # or hit /console in a browser
```

Give Caddy ~30–60 s on first boot to issue the certificate (watch `docker compose logs web`).

## First use

- **Board console**: `https://iexam.osquare.solutions/console/` — sign in with `Seed__BoardAdmin__Email` /
  `Seed__BoardAdmin__Password`.
- **Candidate client**: `https://iexam.osquare.solutions/` — candidates sign in with the exam code, enrollment
  number, CNIC and exam password issued to them (so you first set up courses → subjects → question bank →
  paper → examination → registrations → credentials in the console / via the API).
- **Super Admin console** auth exists in the API (`/api/console/auth`); its dedicated SPA is a later deliverable.

## Operations

| Task | Command (from `deploy/`) |
| --- | --- |
| Tail logs | `docker compose -f docker-compose.prod.yml logs -f api examapi worker` |
| Restart a service | `docker compose -f docker-compose.prod.yml restart api` |
| Update to latest code | `git pull && docker compose -f docker-compose.prod.yml up -d --build` (re-runs the migrator for new migrations) |
| Stop everything | `docker compose -f docker-compose.prod.yml down` (data volumes are kept) |
| Scale the candidate API for an exam day | `docker compose -f docker-compose.prod.yml up -d --scale examapi=4` (Caddy load-balances; keep **worker** at 1) |

### Backups (do this before go-live)

- **Database** is the source of truth. Back it up on a schedule:
  `docker compose -f docker-compose.prod.yml exec sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SQL_SA_PASSWORD" -C -Q "BACKUP DATABASE iexam TO DISK='/var/opt/mssql/backup/iexam.bak' WITH INIT, COMPRESSION"`
  then copy the `iexam-sql` volume's `backup/` file off-host. (A managed SQL service does this for you — see below.)
- **Files volume** `iexam-files` holds generated result/admit-card PDFs — snapshot it too (they can also be
  regenerated from the DB).
- Targets and the full DR procedure are in [`docs/12-hardening-and-operations.md`](../docs/12-hardening-and-operations.md) §5.

## Production hardening (before real candidates)

1. **Use a managed SQL Server** (Azure SQL / RDS) instead of the bundled container: delete the `sqlserver`
   service from `docker-compose.prod.yml`, remove the `migrator`/service `depends_on: sqlserver`, and point
   `ConnectionStrings__Default` at the managed instance. You get automated backups, PITR and HA.
2. **Secrets**: keep `.env` out of git (it is `.dockerignore`d and should be `chmod 600`). Prefer a secrets
   manager / Docker secrets for the pepper/encryption keys. **Rotating `Pii__*` or `ExamCredential__*` makes
   existing encrypted data unreadable** — set them once and keep them safe.
3. **MFA** for staff and Super Admin is not yet enforced (flagged in `docs/10`): restrict console access at the
   network edge (VPN / IP allow-list) until it lands.
4. **Firewall**: expose only 80/443 publicly; keep SQL on the private network (the compose network already does
   this — SQL has no published port).
5. **Observability**: set `OpenTelemetry__OtlpEndpoint` in `.env` to ship metrics/traces to your collector.
6. **Load test** the `examapi` with `tests/load/exam_full_10k.js` against a staging copy before an exam window.

## Alternative: subdomains instead of paths

If you'd rather use `exam.iexam.osquare.solutions` (candidate) and `console.iexam.osquare.solutions` (staff),
add those DNS records and replace the single site block in `Caddyfile` with one block per hostname (candidate
at root of its host; the console SPA then builds with the default base — drop `VITE_BASE` from
`Dockerfile.web`). Keep `/api` and `/exam-api` reverse-proxied on their respective hosts.

## Troubleshooting

- **No certificate / site not loading** → DNS for `iexam.osquare.solutions` isn't pointing at the host yet, or
  port 80/443 is blocked. Check `docker compose logs web`.
- **Console login fails with a cookie warning** → the staff session cookie is `__Host-` + `Secure`; it only
  works over HTTPS. Always use the `https://` URL, never the raw IP or `http://`.
- **`migrator` exits non-zero** → check `ConnectionStrings__Default` and that `sqlserver` became healthy; read
  `docker compose logs migrator`.
- **502 from `/api` or `/exam-api`** → the `api`/`examapi` container is still starting or crashed; check its
  logs. They wait for the migrator to finish first.
