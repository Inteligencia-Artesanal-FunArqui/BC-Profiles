namespace OsitoPolar.Profiles.Service.Interfaces.REST.Resources;

/// <summary>
/// Resource for authentication-specific owner data
/// Used by IAM Service during authentication
/// </summary>
public record OwnerAuthResource(
    int OwnerId,
    decimal Balance,
    int PlanId,
    int MaxUnits
);
