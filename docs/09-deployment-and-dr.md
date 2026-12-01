# 09 — Deployment Architecture, Backup & Disaster Recovery

## 1. Azure deployment (primary region + paired DR region)

```mermaid
flowchart TB
  U[Users / Exam centers] --> FD[Azure Front Door Premium<br/>WAF, TLS, CDN, rate rules, geo/IP rules]
  FD --> SWA[Static SPA assets<br/>Blob static site / CDN]
  FD --> ACA
  subgraph Primary[Primary region — zone redundant]
    subgraph ACA["Azure Container Apps environment (VNet-integrated)"]
      API[iexam-api]
      EXAM[iexam-examapi]
      WRK[iexam-worker]
    end
    SQL[(Azure SQL Business Critical<br/>zone-redundant<br/>iexam + iexam_jobs)]
    RED[(Azure Cache for Redis<br/>zone-redundant)]
    BLOB[(Storage Account<br/>RA-GZRS, private endpoint)]
    KV[Key Vault]
    SIG[Azure SignalR]
    MON[App Insights + Log Analytics]
    ACA -->|private endpoints, Managed Identity| SQL & RED & BLOB & KV
    API --- SIG
  end
  subgraph DR[Secondary region]
    SQL2[(SQL geo-secondary<br/>auto-failover group)]
    ACA2[Container Apps — scaled to 0/1, IaC ready]
  end
  SQL -. async geo-replication .-> SQL2
  BLOB -. geo-replication .-> DR
```

- Everything is **IaC (Bicep)**, deployed by GitHub Actions: build → test → container images (ACR) →
  `Migrator` job (EF migrations + RLS scripts) → blue/green revision switch in Container Apps.
- Network: private endpoints for SQL/Redis/Storage/Key Vault; no public DB access; Managed Identity everywhere.
- **Change freeze** during declared exam windows (deployment pipeline checks the exam calendar).
- Portability: containers (Linux), standard SQL Server, Redis, S3/Blob abstraction, SMTP fallback; the same
  images run on AKS or on-prem Kubernetes/Docker with SQL Server, Redis, MinIO.

Environments: `dev` → `test` → `staging` (production-sized for load tests, scaled down when idle) → `prod`.

## 2. Backup strategy

| Asset | Mechanism | Frequency | Retention |
|-------|-----------|-----------|-----------|
| Azure SQL (`iexam`) | Automated: full weekly, differential 12–24 h, log every 5–10 min (PITR) | continuous | PITR 35 days |
| Azure SQL LTR | Long-term retention | weekly / monthly / yearly | 12 weeks / 12 months / 10 years |
| Pre-exam snapshot | On-demand copy-only backup / database copy | before each exam season & after results publish | 1 year |
| Blob storage | RA-GZRS + soft delete (30 d) + versioning; result cards & audit exports under immutability (WORM) policy | continuous | per retention policy (Q-11) |
| Key Vault | Soft delete + purge protection; keys backed up to the secondary vault | on change | — |
| Configuration | IaC in Git; app settings in Key Vault/App Config | on change | Git history |
| Hangfire DB | PITR (re-creatable; not critical) | continuous | 7 days |

On-prem alternative: SQL Server Agent full (weekly), differential (daily), log (every 5 min) backups to
off-site immutable storage, with the same retention.

## 3. RPO / RTO targets

| Failure | RPO | RTO | Mechanism |
|---------|-----|-----|-----------|
| Single replica / node | 0 | seconds | Container Apps replicas, health probes |
| Availability-zone loss | 0 | < 5 min | Zone-redundant SQL (synchronous replicas), Redis, ACA |
| Region loss | ≤ 5 s (async geo) | ≤ 1 h | SQL failover group, IaC redeploy/scale-up in secondary, Front Door re-route |
| Logical corruption / bad deploy | to any point (PITR) | 2–4 h | PITR restore to new DB, validate, swap |
| Ransomware / deletion | last immutable backup | ≤ 24 h | LTR + immutable Blob, purge-protected vault |

During a live exam, a regional failover could lose ≤ 5 s of ACKed answers; the client journal (kept until
the attempt is final) replays them after failover, and the Controller can extend time for the incident.

## 4. Restore testing

Backups are not considered complete until restored. Quarterly restore drill + one before each exam season:
restore PITR to an isolated server, run integrity checks (`DBCC CHECKDB`), run the result-reconciliation
query set, record timings vs RTO in `/docs/dr-drills/`.

## 5. Operations

Health checks (`/health/live`, `/health/ready` incl. SQL/Redis/Blob), synthetic exam probe every minute
during exam windows, alerts (P95 latency, error rate, SQL CPU > 70 %, outbox lag > 60 s, failed notifications,
security events), runbooks for: exam-day scale-up, incident suspension/extension, failover, credential
re-issue for a center, mass result re-score.
