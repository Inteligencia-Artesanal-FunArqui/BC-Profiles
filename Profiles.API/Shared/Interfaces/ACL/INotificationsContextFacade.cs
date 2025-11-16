namespace OsitoPolar.Profiles.Service.Shared.Interfaces.ACL;

/// <summary>
/// Facade interface for communication with Notifications Service
/// </summary>
public interface INotificationsContextFacade
{
    /// <summary>
    /// Sends a notification when a profile is created
    /// </summary>
    Task NotifyProfileCreatedAsync(string email, string name);

    /// <summary>
    /// Sends a notification when a profile is updated
    /// </summary>
    Task NotifyProfileUpdatedAsync(string email, string name);
}
