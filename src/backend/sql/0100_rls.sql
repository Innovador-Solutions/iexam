-- iExam Row-Level Security (defense in depth behind EF Core query filters). Idempotent.
--
-- The TenantSessionContextInterceptor sets SESSION_CONTEXT('is_board') and ('institution_ids') on each
-- connection. These predicates enforce tenant isolation at the database tier.
--
-- NOTE: RLS is intentionally NOT applied to sec.Users / sec.Roles / sec.UserRoleAssignments: authentication
-- and authorization read those tables BEFORE a tenant context exists (pre-auth). Their isolation is handled
-- in the application layer. RLS is applied to tenant-owned business/PII tables (institutions, campuses, and
-- — in later phases — students, registrations, results).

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
    ADD BLOCK  PREDICATE sec.fn_TenantPredicate(InstitutionId) ON org.Campuses AFTER INSERT
    WITH (STATE = ON);
GO
