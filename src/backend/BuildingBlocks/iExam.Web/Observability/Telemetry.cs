using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace iExam.Web.Observability;

/// <summary>
/// Wires OpenTelemetry metrics + tracing for a host. ASP.NET Core and HTTP client instrumentation plus the
/// platform's own <see cref="IExamMetrics"/> meter are always collected; they are only exported over OTLP when
/// an endpoint is configured (<c>OpenTelemetry:OtlpEndpoint</c> or the standard OTEL_EXPORTER_OTLP_ENDPOINT),
/// so development runs incur no exporter connections (docs/08).
/// </summary>
public static class Telemetry
{
    public static IServiceCollection AddIExamObservability(
        this IServiceCollection services, IConfiguration configuration, string serviceName)
    {
        services.AddSingleton<IExamMetrics>();

        var otlpEndpoint = configuration["OpenTelemetry:OtlpEndpoint"]
            ?? configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var export = !string.IsNullOrWhiteSpace(otlpEndpoint);

        services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(serviceName))
            .WithMetrics(m =>
            {
                m.AddAspNetCoreInstrumentation()
                 .AddHttpClientInstrumentation()
                 .AddMeter(IExamMetrics.MeterName);
                if (export)
                {
                    m.AddOtlpExporter();
                }
            })
            .WithTracing(t =>
            {
                t.AddAspNetCoreInstrumentation()
                 .AddHttpClientInstrumentation();
                if (export)
                {
                    t.AddOtlpExporter();
                }
            });

        return services;
    }
}
