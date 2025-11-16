using System.Net.Http.Json;
using OsitoPolar.Profiles.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.Profiles.Service.Application.ACL.Services;

/// <summary>
/// HTTP Facade for communication with Notifications Service
/// </summary>
public class NotificationsHttpFacade : INotificationsContextFacade
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<NotificationsHttpFacade> _logger;

    public NotificationsHttpFacade(HttpClient httpClient, ILogger<NotificationsHttpFacade> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task NotifyProfileCreatedAsync(string email, string name)
    {
        try
        {
            _logger.LogInformation("Sending profile creation notification to {Email}", email);

            var request = new SendSimpleEmailRequest(
                To: email,
                ToName: name,
                Subject: "Profile Created Successfully",
                Body: $"<h1>Welcome to OsitoPolar!</h1><p>Hi {name}, your profile has been created successfully on OsitoPolar Platform!</p>"
            );

            var response = await _httpClient.PostAsJsonAsync("/api/v1/notifications/emails/simple", request);
            response.EnsureSuccessStatusCode();

            _logger.LogInformation("Profile creation notification sent successfully to {Email}", email);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Failed to send profile creation notification to {Email}", email);
            // No lanzar excepción - la notificación es secundaria
        }
    }

    public async Task NotifyProfileUpdatedAsync(string email, string name)
    {
        try
        {
            _logger.LogInformation("Sending profile update notification to {Email}", email);

            var request = new SendSimpleEmailRequest(
                To: email,
                ToName: name,
                Subject: "Profile Updated Successfully",
                Body: $"<h1>Profile Updated</h1><p>Hi {name}, your profile has been updated successfully on OsitoPolar Platform!</p>"
            );

            var response = await _httpClient.PostAsJsonAsync("/api/v1/notifications/emails/simple", request);
            response.EnsureSuccessStatusCode();

            _logger.LogInformation("Profile update notification sent successfully to {Email}", email);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Failed to send profile update notification to {Email}", email);
            // No lanzar excepción - la notificación es secundaria
        }
    }
}

// DTO matching Notifications Service endpoint
internal record SendSimpleEmailRequest(
    string To,
    string ToName,
    string Subject,
    string Body
);
