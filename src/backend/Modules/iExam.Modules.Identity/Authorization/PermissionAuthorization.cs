using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace iExam.Modules.Identity.Authorization;

/// <summary>Requires the authenticated principal to hold a specific permission claim.</summary>
public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var hasPermission = context.User.HasClaim(AuthorizationClaims.Permission, requirement.Permission);
        if (hasPermission)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// Turns any policy named "iexam:perm:&lt;code&gt;" into a <see cref="PermissionRequirement"/> on demand, so
/// endpoints can call <c>RequireAuthorization(Policy.Permission(Permissions.UsersManage))</c> without
/// registering each policy by hand.
/// </summary>
public sealed class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private const string Prefix = "iexam:perm:";
    private readonly DefaultAuthorizationPolicyProvider _fallback;

    public PermissionPolicyProvider(Microsoft.Extensions.Options.IOptions<AuthorizationOptions> options)
        => _fallback = new DefaultAuthorizationPolicyProvider(options);

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(Prefix, StringComparison.Ordinal))
        {
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(policyName[Prefix.Length..]))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return _fallback.GetPolicyAsync(policyName);
    }
}

/// <summary>Helpers for referencing permission policies from endpoints.</summary>
public static class Policy
{
    public static string Permission(string code) => $"iexam:perm:{code}";
}

/// <summary>
/// Evaluates whether a role assignment's scope covers a target resource — used by resource-based checks
/// (e.g. "approve registrations for this examination's institution").
/// </summary>
public static class ScopeCoverage
{
    public static bool Covers(ClaimsPrincipal user, long institutionId, long? campusId = null)
    {
        if (user.HasClaim(AuthorizationClaims.BoardScope, "1"))
        {
            return true;
        }

        var institutionAllowed = user.HasClaim(AuthorizationClaims.Institution,
            institutionId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (!institutionAllowed)
        {
            return false;
        }

        // If the subject is campus-restricted, the target campus must be in the allowed set.
        var campusClaims = user.FindAll(AuthorizationClaims.Campus).ToList();
        if (campusClaims.Count == 0)
        {
            return true;
        }

        return campusId is not null && campusClaims.Exists(c =>
            c.Value == campusId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
