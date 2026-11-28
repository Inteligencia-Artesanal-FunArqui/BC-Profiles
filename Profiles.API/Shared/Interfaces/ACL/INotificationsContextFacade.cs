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

    /// <summary>
    /// Creates an in-app notification for a user
    /// </summary>
    Task CreateInAppNotificationAsync(int userId, string title, string message);
}
