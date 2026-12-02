using System.Text.Json;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.Notifications.Application;
using iExam.Modules.Notifications.Domain;
using iExam.Modules.Organization.Domain;
using iExam.Modules.Registration.Application;
using iExam.Modules.Registration.Domain;
using iExam.Web;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record RevealCredentialApi(string Reason);
public sealed record ScanApi(string Token, Guid ExamVenuePublicId, string? DeviceId);
public sealed record AttendanceOverrideApi(AttendanceStatus Status, Guid ExamVenuePublicId, string Reason);

public static class CredentialAttendanceEndpoints
{
    private const string BoardName = "Board of Examination";

    public static void MapCredentialAttendanceEndpoints(this IEndpointRouteBuilder app)
    {
        // Issue a credential (returns the password once) and queue delivery by email + WhatsApp.
        app.MapPost("/api/v1/exam-registrations/{publicId:guid}/credential", async (
            Guid publicId, AppDbContext db, CredentialService svc, NotificationService notify) =>
        {
            var result = await svc.GenerateAsync(publicId);
            if (result.IsFailure)
            {
                return ResultExtensions.Problem(result.Error);
            }

            var issued = result.Value;
            var contact = await db.Set<ExamRegistration>()
                .Where(r => r.PublicId == publicId)
                .Join(db.Set<Student>(), r => r.StudentId, s => s.Id, (r, s) => new { s.Email, s.Mobile, s.StudentNo })
                .FirstOrDefaultAsync();

            var payload = JsonSerializer.Serialize(new { issued.ExpiresUtc });
            if (!string.IsNullOrWhiteSpace(contact?.Email))
            {
                await notify.EnqueueAsync(NotificationChannel.Email, "credential.issued", contact.Email!, payload);
            }

            if (!string.IsNullOrWhiteSpace(contact?.Mobile))
            {
                await notify.EnqueueAsync(NotificationChannel.WhatsApp, "credential.issued", contact.Mobile!, payload);
            }

            // The password is returned once here for delivery/printed slips; it is not persisted in plaintext.
            return Results.Ok(new { issued.RegistrationPublicId, issued.Password, issued.ExpiresUtc });
        }).RequireAuthorization(Policy.Permission(Permissions.CredentialsGenerate));

        app.MapPost("/api/v1/exam-registrations/{publicId:guid}/credential/reveal", async (
            Guid publicId, RevealCredentialApi r, CredentialService svc) =>
            (await svc.RevealAsync(publicId, r.Reason)).ToHttpResult(pw => Results.Ok(new { password = pw })))
            .RequireAuthorization(Policy.Permission(Permissions.CredentialsResend));

        // Admit cards.
        app.MapPost("/api/v1/exam-registrations/{publicId:guid}/admit-card", async (Guid publicId, AdmitCardService svc) =>
            (await svc.GenerateAsync(publicId, BoardName)).ToHttpResult(a =>
                Results.Created($"/api/v1/admit-cards/{a.PublicId}", new { publicId = a.PublicId, qrToken = a.QrToken })))
            .RequireAuthorization(Policy.Permission(Permissions.AdmitCardsGenerate));

        app.MapGet("/api/v1/admit-cards/{publicId:guid}/pdf", async (Guid publicId, AdmitCardService svc) =>
        {
            var result = await svc.DownloadAsync(publicId);
            return result.ToHttpResult(bytes => Results.File(bytes, "application/pdf", $"admit-card-{publicId}.pdf"));
        }).RequireAuthorization(Policy.Permission(Permissions.AdmitCardsDownload));

        // Attendance: QR scan at the centre.
        app.MapPost("/api/v1/attendance/scan", async (ScanApi r, AppDbContext db, AttendanceService svc) =>
        {
            var venue = await db.Set<ExamVenue>().FirstOrDefaultAsync(v => v.PublicId == r.ExamVenuePublicId);
            if (venue is null)
            {
                return Results.NotFound(new { errorCode = "venue.not_found" });
            }

            var result = await svc.ScanAsync(r.Token, venue.Id, r.DeviceId);
            return result.ToHttpResult(s => Results.Ok(s));
        }).RequireAuthorization(Policy.Permission(Permissions.AttendanceScan));

        app.MapPost("/api/v1/exam-registrations/{publicId:guid}/attendance/override", async (
            Guid publicId, AttendanceOverrideApi r, AppDbContext db, AttendanceService svc) =>
        {
            var venue = await db.Set<ExamVenue>().FirstOrDefaultAsync(v => v.PublicId == r.ExamVenuePublicId);
            if (venue is null)
            {
                return Results.NotFound(new { errorCode = "venue.not_found" });
            }

            return (await svc.ManualOverrideAsync(publicId, r.Status, venue.Id, r.Reason)).ToHttpResult(Results.NoContent());
        }).RequireAuthorization(Policy.Permission(Permissions.AttendanceManualOverride));
    }
}
