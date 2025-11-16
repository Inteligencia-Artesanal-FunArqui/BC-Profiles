namespace OsitoPolar.Profiles.Service.Shared.Interfaces.ACL;

/// <summary>
/// Facade interface for communication with Subscriptions Service
/// </summary>
public interface ISubscriptionsContextFacade
{
    /// <summary>
    /// Checks if a user can add more clients based on their subscription plan
    /// </summary>
    Task<bool> CanAddMoreClientsAsync(int userId);

    /// <summary>
    /// Gets the maximum number of clients allowed for a user's subscription plan
    /// </summary>
    Task<int> GetMaxClientsAsync(int userId);
}
