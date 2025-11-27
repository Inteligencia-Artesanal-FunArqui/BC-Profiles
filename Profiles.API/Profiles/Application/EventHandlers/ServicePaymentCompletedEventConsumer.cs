using MassTransit;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Shared.Domain.Repositories;
using OsitoPolar.Profiles.Service.Shared.Interfaces.ACL;
using OsitoPolar.Shared.Events.Events;

namespace OsitoPolar.Profiles.Service.Application.EventHandlers;

/// <summary>
/// Consumer for ServicePaymentCompletedEvent from Subscriptions Service
/// Updates provider balance when a service payment is completed
/// </summary>
public class ServicePaymentCompletedEventConsumer : IConsumer<ServicePaymentCompletedEvent>
{
    private readonly IRenterProviderRepository _providerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationsContextFacade _notificationsFacade;
    private readonly ILogger<ServicePaymentCompletedEventConsumer> _logger;

    public ServicePaymentCompletedEventConsumer(
        IRenterProviderRepository providerRepository,
        IUnitOfWork unitOfWork,
        INotificationsContextFacade notificationsFacade,
        ILogger<ServicePaymentCompletedEventConsumer> logger)
    {
        _providerRepository = providerRepository;
        _unitOfWork = unitOfWork;
        _notificationsFacade = notificationsFacade;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ServicePaymentCompletedEvent> context)
    {
        var paymentEvent = context.Message;

        _logger.LogInformation(
            "[Profiles] Received ServicePaymentCompletedEvent: WorkOrderId={WorkOrderId}, ProviderId={ProviderId}, Amount={Amount}",
            paymentEvent.WorkOrderId, paymentEvent.ProviderId, paymentEvent.ProviderAmount);

        try
        {
            // Find provider by ID
            var provider = await _providerRepository.FindByIdAsync(paymentEvent.ProviderId);
            if (provider == null)
            {
                _logger.LogWarning(
                    "[Profiles] Provider not found for ProviderId={ProviderId}. Cannot update balance.",
                    paymentEvent.ProviderId);
                return;
            }

            // Record the service revenue (increases balance)
            var description = $"Service payment for WorkOrder #{paymentEvent.WorkOrderId}";
            provider.RecordServiceRevenue(paymentEvent.ProviderAmount, description);

            _providerRepository.Update(provider);
            await _unitOfWork.CompleteAsync();

            _logger.LogInformation(
                "[Profiles] Provider {ProviderId} balance updated: +{Amount}. New balance: {Balance}",
                paymentEvent.ProviderId, paymentEvent.ProviderAmount, provider.Balance);

            // Send notification to provider
            try
            {
                await _notificationsFacade.CreateInAppNotificationAsync(
                    provider.UserId,
                    "Payment Received",
                    $"You received ${paymentEvent.ProviderAmount:F2} for Work Order #{paymentEvent.WorkOrderId}. Platform fee: ${paymentEvent.PlatformFee:F2}");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Profiles] Failed to send notification to provider {ProviderId}", paymentEvent.ProviderId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[Profiles] Error processing ServicePaymentCompletedEvent for ProviderId={ProviderId}",
                paymentEvent.ProviderId);
            throw; // Trigger retry
        }
    }
}
