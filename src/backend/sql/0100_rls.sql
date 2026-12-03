-- iExam Row-Level Security (defense in depth behind EF Core query filters). Idempotent.
--
-- The TenantSessionContextInterceptor sets SESSION_CONTEXT('is_board') and ('institution_ids') on each
-- connection. These predicates enforce tenant isolation at the database tier.
--
-- NOTE: RLS is intentionally NOT applied to sec.Users / sec.Roles / sec.UserRoleAssignments: authentication
-- and authorization read those tables BEFORE a tenant context exists (pre-auth). Their isolation is handled
-- in the application layer. RLS is applied to tenant-owned business/PII tables (institutions, campuses,
-- students, academic master records, course enrollments, eligibility evaluations, exam registrations and
-- results).
--
-- The exam-delivery tables (dlv.*) are deliberately NOT under RLS: they are the 10k-concurrent hot path,
-- written and read almost entirely by the server-authoritative delivery/scoring backend (Board-scoped at the
-- DB tier), and candidate ownership is already enforced by the three-factor credential and the signed session
-- token. Their child result rows (res.SubjectResults, res.ResultCards) inherit isolation from their RLS-
-- protected parent res.Results and carry no InstitutionId of their own.

------------------------------------------------------------------------------------------------------------
-- Drop the policy first so the predicate function can be (re)created (idempotent re-runs).
------------------------------------------------------------------------------------------------------------
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = 'TenantSecurityPolicy' AND schema_id = SCHEMA_ID('sec'))
    DROP SECURITY POLICY sec.TenantSecurityPolicy;
GO

------------------------------------------------------------------------------------------------------------
-- Predicate: a row is visible when the session is Board-scoped, or its institution id is in the session list.
-- @InstitutionId is the owning institution id (for org.Institutions this is the row's own Id).
------------------------------------------------------------------------------------------------------------
CREATE OR ALTER FUNCTION sec.fn_TenantPredicate(@InstitutionId bigint)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    SELECT 1 AS ok
    WHERE
        TRY_CAST(SESSION_CONTEXT(N'is_board') AS bit) = 1
        OR @InstitutionId IN (
            SELECT TRY_CAST(value AS bigint)
            FROM STRING_SPLIT(CONVERT(nvarchar(4000), SESSION_CONTEXT(N'institution_ids')), ',')
            WHERE value <> N''
        );
GO

CREATE SECURITY POLICY sec.TenantSecurityPolicy
    ADD FILTER PREDICATE sec.fn_TenantPredicate(Id)            ON org.Institutions,
    ADD BLOCK  PREDICATE sec.fn_TenantPredicate(Id)            ON org.Institutions AFTER INSERT,
    ADD FILTER PREDICATE sec.fn_TenantPredicate(InstitutionId) ON org.Campuses,
    ADD BLOCK  PREDICATE sec.fn_TenantPredicate(InstitutionId) ON org.Campuses AFTER INSERT,

    ADD FILTER PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.Students,
    ADD BLOCK  PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.Students AFTER INSERT,
    ADD FILTER PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.AcademicMasterRecords,
    ADD BLOCK  PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.AcademicMasterRecords AFTER INSERT,
    ADD FILTER PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.CourseEnrollments,
    ADD BLOCK  PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.CourseEnrollments AFTER INSERT,
    ADD FILTER PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.EligibilityEvaluations,
    ADD BLOCK  PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.EligibilityEvaluations AFTER INSERT,
    ADD FILTER PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.ExamRegistrations,
    ADD BLOCK  PREDICATE sec.fn_TenantPredicate(InstitutionId) ON reg.ExamRegistrations AFTER INSERT,

    ADD FILTER PREDICATE sec.fn_TenantPredicate(InstitutionId) ON res.Results,
    ADD BLOCK  PREDICATE sec.fn_TenantPredicate(InstitutionId) ON res.Results AFTER INSERT
    WITH (STATE = ON);
GO
