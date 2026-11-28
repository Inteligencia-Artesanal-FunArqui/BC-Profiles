using MassTransit;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Inbox;
using OsitoPolar.Profiles.Service.Shared.Interfaces.ACL;
using OsitoPolar.Shared.Events.Events;

namespace OsitoPolar.Profiles.Service.Application.EventHandlers;

/// <summary>
/// Credits the provider balance when a service payment completes.
/// Idempotent: keyed by Stripe session, so a redelivered event credits at most once.
/// </summary>
public class ServicePaymentCompletedEventConsumer(
    IRenterProviderRepository providerRepository,
    IInbox inbox,
    INotificationsContextFacade notificationsFacade,
    ILogger<ServicePaymentCompletedEventConsumer> logger) : IConsumer<ServicePaymentCompletedEvent>
{
    public async Task Consume(ConsumeContext<ServicePaymentCompletedEvent> context)
    {
        var ev = context.Message;
        var key = string.IsNullOrEmpty(ev.StripeSessionId) ? $"sp:{ev.ServicePaymentId}" : ev.StripeSessionId;
        int? notifyUserId = null;

        var processed = await inbox.RunOnceAsync("ServicePaymentCompleted", key, async () =>
        {
            var provider = await providerRepository.FindByIdAsync(ev.ProviderId);
            if (provider == null)
            {
                logger.LogWarning("[Profiles] Provider {ProviderId} not found, balance not credited", ev.ProviderId);
                return;
            }
            provider.RecordServiceRevenue(ev.ProviderAmount, $"Service payment for WorkOrder #{ev.WorkOrderId}");
            providerRepository.Update(provider);
            notifyUserId = provider.UserId;
        });

        if (!processed) { logger.LogInformation("[Profiles] Duplicate ServicePaymentCompleted {Key} ignored", key); return; }

        if (notifyUserId is int userId)
        {
            try
            {
                await notificationsFacade.CreateInAppNotificationAsync(userId, "Payment Received",
                    $"You received ${ev.ProviderAmount:F2} for Work Order #{ev.WorkOrderId}. Platform fee: ${ev.PlatformFee:F2}");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "[Profiles] Failed to notify provider {ProviderId}", ev.ProviderId);
            }
        }
    }
}
