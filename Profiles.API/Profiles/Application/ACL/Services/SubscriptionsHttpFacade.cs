using System.Net.Http.Json;
using OsitoPolar.Profiles.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.Profiles.Service.Application.ACL.Services;

/// <summary>
/// HTTP Facade for communication with Subscriptions Service
/// </summary>
public class SubscriptionsHttpFacade : ISubscriptionsContextFacade
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<SubscriptionsHttpFacade> _logger;

    public SubscriptionsHttpFacade(HttpClient httpClient, ILogger<SubscriptionsHttpFacade> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<bool> CanAddMoreClientsAsync(int userId)
    {
        try
        {
            _logger.LogInformation("Checking if user {UserId} can add more clients", userId);

            var response = await _httpClient.GetAsync($"/api/v1/subscriptions/user/{userId}/can-add-clients");

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("User {UserId} can add more clients", userId);
                return true;
            }

            _logger.LogWarning("User {UserId} cannot add more clients or subscription check failed", userId);
            return false;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to check subscription limits for user {UserId}", userId);
            // Por defecto rechazar si el servicio está caído (fail closed)
            return false;
        }
    }

    public async Task<int> GetMaxClientsAsync(int userId)
    {
        try
        {
            _logger.LogInformation("Fetching max clients for user {UserId}", userId);

            var response = await _httpClient.GetAsync($"/api/v1/subscriptions/user/{userId}");
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<SubscriptionResponse>();

            if (result == null)
            {
                _logger.LogWarning("Received null response from Subscriptions Service for user {UserId}", userId);
                return 5; // Default limit
            }

            _logger.LogInformation("User {UserId} has max {MaxClients} clients allowed", userId, result.MaxClients);
            return result.MaxClients;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch max clients for user {UserId}", userId);
            // Default a un límite bajo si falla (5 clients)
            return 5;
        }
    }
}

// DTO for Subscriptions Service response
public record SubscriptionResponse(int Id, string PlanName, int MaxClients);
