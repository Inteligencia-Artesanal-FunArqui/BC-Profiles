using MassTransit;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Inbox;
using OsitoPolar.Shared.Events.Events;

namespace OsitoPolar.Profiles.Service.Application.EventHandlers;

/// <summary>Credits the provider's rental earnings, at most once per Stripe session.</summary>
public class EquipmentRentalCompletedEventConsumer(
    IRenterProviderRepository providerRepository,
    IInbox inbox,
    ILogger<EquipmentRentalCompletedEventConsumer> logger) : IConsumer<EquipmentRentalCompletedEvent>
{
    public async Task Consume(ConsumeContext<EquipmentRentalCompletedEvent> context)
    {
        var ev = context.Message;
        var key = string.IsNullOrEmpty(ev.StripeSessionId) ? $"rental:{ev.EquipmentId}:{ev.RentalStartDate:O}" : ev.StripeSessionId;

        var processed = await inbox.RunOnceAsync("EquipmentRentalCompleted", key, async () =>
        {
            var provider = await providerRepository.FindByIdAsync(ev.ProviderId);
            if (provider == null)
            {
                logger.LogWarning("[Profiles] Provider {ProviderId} not found, rental not credited", ev.ProviderId);
                return;
            }
            provider.RecordServiceRevenue(ev.ProviderAmount, $"Rental of equipment #{ev.EquipmentId}");
            providerRepository.Update(provider);
        });

        if (!processed) logger.LogInformation("[Profiles] Duplicate EquipmentRentalCompleted {Key} ignored", key);
    }
}
