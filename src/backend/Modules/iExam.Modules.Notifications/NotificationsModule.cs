using iExam.Infrastructure.Persistence;
using iExam.Modules.Notifications.Application;
using iExam.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.Notifications;

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services)
    {
        ModelRegistry.Register(typeof(NotificationsModule).Assembly);
        services.AddScoped<NotificationService>();
        // Dev sender: logs and marks Sent. Production registers ACS/SMTP + Meta WhatsApp senders per channel.
        services.AddSingleton<INotificationSender, LoggingNotificationSender>();
        return services;
    }
}

internal sealed class OutboundMessageConfig : IEntityTypeConfiguration<OutboundMessage>
{
    public void Configure(EntityTypeBuilder<OutboundMessage> b)
    {
        b.ToTable("OutboundMessages", "ntf");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.TemplateCode).HasMaxLength(100);
        b.Property(x => x.Recipient).HasMaxLength(256);
        b.Property(x => x.PayloadJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ProviderMessageId).HasMaxLength(200);
        b.Property(x => x.LastError).HasMaxLength(2000);
        b.HasIndex(x => x.Id).HasFilter("[Status] = 0").HasDatabaseName("IX_Outbound_Pending");
    }
}
