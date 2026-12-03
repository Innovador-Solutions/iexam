# 04 — Security & Multi-Tenant Architecture

## 1. Tenant model

```
Board (single, the authority — not a tenant)
 └── Institution  (TENANT boundary)
      └── Campus  (sub-scope inside a tenant)
```

A principal's **effective scope** is the union of its role assignments:

| Assignment scope | Can see |
|------------------|---------|
| Board | All institutions (subject to permission) |
| Institution X | Institution X and all its campuses |
| Campus Y | Only campus Y of its institution |
| Examination / ExamPaper / Course / Subject / ExamCenter | Narrow Board-side scopes (e.g. Setter for Course C only) |

## 2. Isolation — four layers (no single point of failure)

```mermaid
flowchart TB
  R[HTTP request] --> A[1. Authentication<br/>principal → UserId, AuthScheme]
  A --> T[2. TenantContext built server-side<br/>from DB role assignments, cached in Redis<br/>NEVER from client-supplied ids]
  T --> P[3. Authorization policy<br/>Permission + resource-scope check<br/>e.g. registrations.approve on Examination E]
  P --> S[4a. Service/query layer<br/>EF Core global query filters on InstitutionId/CampusId]
  S --> D[4b. SQL Server Row-Level Security<br/>SESSION_CONTEXT set per connection by EF interceptor]
  D --> DB[(Data)]
```

1. **Tenant context is derived, not supplied.** `ITenantContext` exposes `IsBoardScope`, `InstitutionIds`,
   `CampusIds`. A route like `/institutions/{id}/students` is checked against the context; mismatch → 404
   (not 403, to avoid existence disclosure).
2. **Resource-based authorization.** Every handler loads the resource (by `PublicId`) *through* the filtered
   query and passes it to `IAuthorizationService.AuthorizeAsync(user, resource, "Permission:xyz")`.
3. **Global query filters** on every tenant-owned entity: `e => ctx.IsBoardScope || ctx.InstitutionIds.Contains(e.InstitutionId)`
   (+ campus filter when campus-scoped). Bypass (`IgnoreQueryFilters`) is banned by an analyzer except in
   allow-listed Board/Worker code paths.
4. **Row-Level Security** on PII and tenant tables (`reg.Student`, `reg.ExamRegistration`, `res.Result`,
   `sec.User`, …):
   ```sql
   CREATE FUNCTION sec.fn_TenantPredicate(@InstitutionId bigint)
   RETURNS TABLE WITH SCHEMABINDING AS
   RETURN SELECT 1 AS ok
   WHERE CAST(SESSION_CONTEXT(N'is_board') AS bit) = 1
      OR @InstitutionId IN (SELECT CAST(value AS bigint)
                            FROM STRING_SPLIT(CAST(SESSION_CONTEXT(N'institution_ids') AS nvarchar(4000)), ','));
   CREATE SECURITY POLICY sec.TenantPolicy
     ADD FILTER PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.Student,
     ADD BLOCK  PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.Student AFTER INSERT
     -- … repeated per table
     WITH (STATE = ON);
   ```
   A `DbConnectionInterceptor` sets `SESSION_CONTEXT` (read-only flag) when a pooled connection opens.
   Delivery hot tables (`dlv.CandidateAnswer`, `dlv.CandidatePaperItem`) are **not** RLS-protected (cost);
   they are reachable only via an attempt bound to the authenticated exam session, and contain no PII.
5. **Tests**: an automated tenant-isolation suite calls every endpoint as Institution A with Institution B's
   ids and asserts 404/empty. Runs in CI on every PR.

Future "database per tenant": all tenant data access goes through `ITenantConnectionResolver`; switching to
per-tenant databases changes the resolver, not module code.

## 3. Authentication schemes

| Scheme | Users | Mechanism | Session |
|--------|-------|-----------|---------|
| `PlatformAdmin` | Super Admins | Separate store `sec.PlatformAdmin`; password (≥ 14 chars, breached-password check) + **mandatory** TOTP or passkey (FIDO2) | Cookie `__Host-iexam-console`; 15 min idle / 8 h absolute; re-auth (step-up) for sensitive ops |
| `Staff` | Board & institution users | ASP.NET Core Identity; MFA mandatory for Board roles, policy for institution roles | Cookie `__Host-iexam`; 30 min idle (configurable) |
| `Student` | Students (portal) | Student ID + OTP via email/WhatsApp (Q-02) | Cookie; 30 min |
| `ExamSession` | Candidates | **Three factors** — enrollment number + CNIC/B-Form + exam password/OTP, all matching the approved registration → opaque 256-bit session token (hash stored) | Cookie on `exam.` host; valid until attempt end |

Common controls: account lockout (5 failures / 15 min, configurable), per-account and per-IP rate limits
(**per-IP limits are high** for exam login because a whole center shares one NAT IP), credential-stuffing
detection (failure-rate alerts), login/security events in `aud.SecurityEvent`, device/IP capture,
HttpOnly + Secure + SameSite=Strict cookies, antiforgery token header on all unsafe methods.

## 4. Super Admin console — isolation

- Separate table, separate scheme, separate SPA build, separate host name. A Super Admin is **not** a row in
  `sec.User`, so it can never appear in tenant user directories, reports or role lists.
- Super Admin actions on tenant data are audited with `ActorType = Platform`; tenant-facing audit views
  render these as "Board System Administration" (no identity disclosed) while the full record is
  visible only in the console.
- Granting/revoking Super Admin: requires step-up MFA; optional **two-person rule** (second Super Admin
  approves) — Board setting, default ON. The last active Super Admin cannot be revoked.
- Optional IP allowlist enforced at Front Door **and** in the app (defense in depth).
- Break-glass account: sealed credentials, use triggers immediate alert to all Super Admins.
- Alerts (email/WhatsApp) on: Super Admin login from new device/IP, privilege grant/revoke, result override,
  exam reopen, settings change in Security category.

## 5. Authorization model

`Permission` = `<module>.<operation>` (data, seeded, extendable). `Role` = named set of permissions
(configurable via Setup; system roles cannot be deleted but can be edited by Board Admin). A
`UserRoleAssignment` binds role → user with a **scope** and validity period. The policy check is:

```
allowed(user, permission, resource) =
  ∃ assignment a ∈ user.assignments :
     permission ∈ a.role.permissions
     ∧ now ∈ [a.validFrom, a.validTo)
     ∧ covers(a.scope, resource.scopeChain)      // e.g. Campus ⊂ Institution ⊂ Board
  ∧ ¬ violatesSeparationOfDuties(user, permission, resource)
```

**Separation-of-duties rules** (Board can relax individually, each relaxation audited):

| Rule | Default |
|------|---------|
| Checker ≠ Setter of the same paper version | Enforced |
| Registration approver ≠ submitter | Enforced |
| A user registering candidates at institution X may not set/check papers of examinations X participates in | Warn |
| Result override requires reason + second approver | Enforced for Controller Assistant |

## 6. Role / permission matrix (defaults)

Legend: ● full · ◐ scoped/own · R read-only · — none. Board Admin (BA), Setter (SET), Checker (CHK),
Registrar (REG), Controller (CTL), Controller Assistant (CTA, delegated subset of CTL), Invigilator (INV),
Institution Admin (IA), Factotum (FAC), Student (STU). Super Admin has all, outside this matrix.

| Permission | BA | SET | CHK | REG | CTL | CTA | INV | IA | FAC | STU |
|------------|----|-----|-----|-----|-----|-----|-----|----|-----|-----|
| users.manage | ● | — | — | — | — | — | — | ◐ campus users | — | — |
| roles.manage / settings.manage | ● | — | — | — | — | — | — | ◐ tenant settings | — | — |
| institutions.manage / campuses.manage | ● | — | — | R | R | R | — | ◐ profile | R own | — |
| examcenters.manage | ● | — | — | ● | R | R | R | — | — | — |
| courses/semesters/subjects.manage | ● | R | R | R | R | R | — | R | R | — |
| questions.view | — | ◐ | ◐ | — | — | — | — | — | — | — |
| questions.create / import | — | ◐ | — | — | — | — | — | — | — | — |
| questions.check / approve | — | — | ◐ | — | — | — | — | — | — | — |
| papers.create / edit / submit | — | ◐ | — | — | — | — | — | — | — | — |
| papers.review / approve / reject / return | — | — | ◐ | — | — | — | — | — | — | — |
| examinations.schedule / publish / cancel | ● | — | — | ● | R | R | — | R | R | — |
| venues.manage (catalogue) | ● | — | — | ● | R | R | — | — | — | — |
| sittings.set-time (venue exam time within lifetime) | ● | — | — | ◐ | ● | ● | — | — | — | — |
| students.create / edit / import | — | — | — | ◐ exceptions | — | — | — | ◐ | ◐ | — |
| registrations.submit | — | — | — | — | — | — | — | ◐ | ◐ | — |
| registrations.approve / reject | — | — | — | ● | — | — | — | — | — | — |
| credentials.generate / resend | — | — | — | ● | ◐ resend | — | — | — | — | — |
| admitcards.generate | — | — | — | ● | — | — | — | — | — | — |
| admitcards.download | — | — | — | ● | R | R | — | ◐ | ◐ | ◐ own |
| attendance.scan | — | — | — | ● | ● | ● | ◐ center | — | — | — |
| attendance.manual-override | — | — | — | ● | ● | — | — | — | — | — |
| monitoring.view | R | — | — | R | ● | ● | ◐ center | — | — | — |
| incidents.manage / time.extend | — | — | — | — | ● | ◐ | ◐ report | — | — | — |
| attempts.reopen / disqualify | — | — | — | — | ● (+reason) | — | — | — | — | — |
| results.view | R | — | — | R | ● | ● | — | ◐ | ◐ | ◐ own |
| results.release / withhold | — | — | — | — | ● | — | — | — | — | — |
| results.export | R | — | — | R | ● | ● | — | ◐ | ◐ | — |
| results.override | — | — | — | — | ● (+2nd approver) | — | — | — | — | — |
| audit.view | ● | — | — | — | R exam | — | — | ◐ tenant | — | — |
| reports.view | ● | — | — | ● | ● | ● | — | ◐ | ◐ | — |

## 6a. Evaluation-parameter overrides (open & audited)

Subject weightage, marks and pass criteria are set by the Board. The **only** way they subsequently change is
an authorized override (`examinations.override-params`, granted to Controller / Board Admin / Super Admin),
governed by the rules in `00-decisions §D-GOV`:

- Change is written with before/after values, actor, timestamp and **mandatory reason** to the hash-chained
  audit log, in the same transaction as the change.
- The Board is **always notified that an authorized override occurred** on the examination (a non-hideable
  flag on the examination record). The **detail** (who/what/why) is gated by `audit.view-override-detail`, so
  the Board can restrict which of its users see specifics — but never the fact that a change happened.
- Pre-publication overrides re-run paper re-approval/snapshot (doc 05); post-publication overrides re-score
  and create a new result revision with re-notification (doc 07 §6).
- The system has **no capability** to conceal that a change occurred, nor to present parameters that differ
  from those actually used to evaluate candidates. Any attempt to read "current parameters" returns the real,
  in-effect values. This is enforced by: a single source of truth for effective parameters, the
  non-hideable override flag, and an architecture test asserting no "display vs effective" divergence path.

## 7. Exam integrity & answer-key protection

- Answer keys (`IsCorrect`, snapshot correctness) are excluded from all ExamApi DTOs; enforced by
  architecture test (no ExamApi response type may reference `IsCorrect`) and an integration test that scans
  every candidate response body for key material.
- Candidate options are addressed by **opaque per-candidate display positions**; the server maps positions →
  canonical option via the stored `OptionOrder`. The client never learns canonical indices.
- Question images are served through short-lived SAS URLs (valid only while the attempt is `InProgress`).
- Paper content is never sent before the attempt starts; nothing is cached by the service worker except
  the app shell.
- Saves accepted only for: active session token ∧ attempt `InProgress` ∧ server time ≤ deadline + grace.

## 8. OWASP controls checklist (mapped to brief §32)

| Threat | Control |
|--------|---------|
| SQL injection | EF Core/Dapper parameterization only; analyzer bans string-concatenated SQL |
| XSS | React escaping; rich text (question content) sanitized server-side (HtmlSanitizer allow-list) on save; strict CSP (`default-src 'self'`, nonce scripts) |
| CSRF | SameSite=Strict + antiforgery header token |
| Broken access control / IDOR | Scoped policies, random PublicIds, query filters, RLS, isolation test suite |
| Session hijacking | `__Host-` cookies, rotation on privilege change, idle/absolute timeout, session list + revoke |
| Credential stuffing / brute force | Lockout, rate limiting, breached-password check, MFA |
| Replay | Idempotency keys; `ClientSeq` monotonic per slot; nonce-bound QR scan |
| API abuse | ASP.NET rate limiter + Front Door WAF rate rules; payload size limits |
| Malicious uploads | Type sniffing (magic bytes), size limits, image re-encoding (strips payloads/EXIF), Defender for Storage malware scan, separate storage account, never served inline from app origin |
| Data leakage | DTO allow-lists, PII encryption (`NationalId` AES-GCM + keyed hash), TDE at rest, TLS 1.2+ |
| Exam tampering / answer manipulation | Server timer, server scoring, session binding, append-only answer events, attempt state machine with conditional updates |
| Security headers | HSTS, CSP, X-Content-Type-Options, Referrer-Policy, Permissions-Policy, frame-ancestors 'none' |

## 9. Secrets & keys

Azure Key Vault: DB credentials (prefer Managed Identity → no secrets), exam-password pepper (versioned),
credential encryption key (envelope), QR HMAC key, PII encryption key, SMTP/ACS/WhatsApp tokens.
Data Protection keys persisted to Blob + protected with Key Vault. No secret in source, appsettings or images.

## 10. Audit logging

`aud.AuditLog(Id, OccurredAtUtc, ActorType, ActorId, ActorRole, InstitutionId, Action, EntityType,
EntityPublicId, BeforeJson, AfterJson, Reason, Ip, UserAgent, SessionId, CorrelationId, PrevHash, Hash)`.

- Written in the **same transaction** as the change (via `SaveChanges` interceptor + explicit domain audit
  calls) → no change without audit.
- App DB principal has `INSERT, SELECT` only on `aud` schema (no `UPDATE/DELETE`); Super Admin console has
  read-only viewing; retention purge is a DBA-only job.
- Per-day hash chain (`Hash = SHA256(PrevHash ‖ row)`) gives tamper evidence; daily chain head exported to
  immutable Blob (WORM policy).
- Every event listed in brief §33 maps to an `Action` code (catalogue in Phase 2).
