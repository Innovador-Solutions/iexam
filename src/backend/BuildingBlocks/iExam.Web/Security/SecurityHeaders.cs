using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace iExam.Web.Security;

/// <summary>
/// Adds OWASP-recommended response headers for the JSON APIs (docs/03 §security). The APIs serve no HTML, so
/// the CSP is a lock-everything-down policy; browsers that honour it will refuse to render any response as a
/// document. HSTS is emitted so a compliant browser pins HTTPS for the host.
/// </summary>
public static class SecurityHeaders
{
    public static IApplicationBuilder UseIExamSecurityHeaders(this IApplicationBuilder app)
    {
        return app.Use(async (ctx, next) =>
        {
            var h = ctx.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "no-referrer";
            h["X-Permitted-Cross-Domain-Policies"] = "none";
            h["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            h["Cross-Origin-Resource-Policy"] = "same-origin";
            h["Cache-Control"] = "no-store";
            if (ctx.Request.IsHttps)
            {
                h["Strict-Transport-Security"] = "max-age=63072000; includeSubDomains";
            }

            // Don't advertise the server/runtime.
            h.Remove("Server");
            h.Remove("X-Powered-By");

            await next();
        });
    }
}
