namespace OsitoPolar.Profiles.Service.Interfaces.REST.Resources;

/// <summary>
/// Resource representing a Provider profile
/// </summary>
public record ProviderResource(
    int Id,
    int UserId,
    string CompanyName,
    string ContactName,
    string Email,
    string Address,
    decimal Balance,
    int PlanId,
    int MaxClients,
    string? TaxId
);
