namespace OsitoPolar.Profiles.Service.Interfaces.REST.Resources;

/// <summary>
/// Resource representing an Owner profile
/// </summary>
public record OwnerResource(
    int Id,
    int UserId,
    string FullName,
    string Email,
    string Address,
    decimal Balance,
    int PlanId,
    int MaxUnits
);
