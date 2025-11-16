namespace OsitoPolar.Profiles.Service.Interfaces.REST.Resources;

/// <summary>
/// Resource for authentication-specific provider data
/// Used by IAM Service during authentication
/// </summary>
public record ProviderAuthResource(
    int ProviderId,
    decimal Balance,
    int PlanId,
    int MaxClients,
    string CompanyName
);
