using MassTransit;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Inbox;
using OsitoPolar.Shared.Events.Events;

namespace OsitoPolar.Profiles.Service.Application.EventHandlers;

/// <summary>
/// Consumer for UserRegisteredEvent from IAM Service
/// Creates an Owner profile when a new user registers
/// </summary>
public class UserRegisteredEventConsumer : IConsumer<UserRegisteredEvent>
{
    private readonly ILogger<UserRegisteredEventConsumer> _logger;
    private readonly IInbox _inbox;

    public UserRegisteredEventConsumer(
        ILogger<UserRegisteredEventConsumer> logger,
        IInbox inbox)
    {
        _logger = logger;
        _inbox = inbox;
    }

    public async Task Consume(ConsumeContext<UserRegisteredEvent> context)
    {
        var userEvent = context.Message;

        _logger.LogInformation(
            "[Profiles] Received UserRegisteredEvent for UserId={UserId}, Username={Username}, Role={Role}",
            userEvent.UserId, userEvent.Username, userEvent.Role);

        try
        {
            // Redelivered registrations are recorded once; the handler is otherwise log-only.
            if (!await _inbox.RunOnceAsync("UserRegistered", $"user:{userEvent.UserId}", () => Task.CompletedTask))
            {
                _logger.LogInformation("[Profiles] Duplicate UserRegisteredEvent for UserId={UserId} ignored", userEvent.UserId);
                return;
            }

            // Only create Owner profile if user role is "Owner"
            if (userEvent.Role.Equals("Owner", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation("[Profiles] Creating Owner profile for UserId={UserId}", userEvent.UserId);

                // For now, we'll log that the owner should be created
                // In a real implementation, you would call the Profiles API or use repository directly
                // This is a simplified version since we're in the same service

                _logger.LogInformation(
                    "[Profiles] Owner profile creation triggered for UserId={UserId}. " +
                    "In production, frontend or IAM service should call POST /api/v1/profiles/owners endpoint.",
                    userEvent.UserId);

                // NOTE: The actual owner creation happens via HTTP POST to /api/v1/profiles/owners
                // from the frontend after user registration, with additional profile details
            }
            else
            {
                _logger.LogInformation(
                    "[Profiles] Skipping Owner creation for UserId={UserId} - Role is {Role}, not Owner",
                    userEvent.UserId, userEvent.Role);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[Profiles] Error processing UserRegisteredEvent for UserId={UserId}",
                userEvent.UserId);

            // Throw to trigger retry policy
            throw;
        }
    }
}
