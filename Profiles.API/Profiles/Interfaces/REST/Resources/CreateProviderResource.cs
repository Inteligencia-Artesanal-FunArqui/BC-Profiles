namespace OsitoPolar.Profiles.Service.Interfaces.REST.Resources;

/// <summary>
/// Resource for creating a new Provider profile
/// </summary>
public record CreateProviderResource(
    int UserId,
    string CompanyName,
    string ContactFirstName,
    string ContactLastName,
    string Email,
    string Street,
    string Number,
    string City,
    string PostalCode,
    string Country,
    int PlanId,
    int MaxClients,
    string? TaxId
);
