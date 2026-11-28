namespace OsitoPolar.Profiles.Service.Interfaces.REST.Resources;

/// <summary>
/// Resource for creating a new Owner profile
/// </summary>
public record CreateOwnerResource(
    int UserId,
    string FirstName,
    string LastName,
    string Email,
    string Street,
    string Number,
    string City,
    string PostalCode,
    string Country,
    int PlanId,
    int MaxUnits
);
