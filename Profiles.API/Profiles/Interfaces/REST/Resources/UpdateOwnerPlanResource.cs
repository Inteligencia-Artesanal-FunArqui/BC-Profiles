namespace OsitoPolar.Profiles.Service.Interfaces.REST.Resources;

/// <summary>
/// Resource for updating an Owner's subscription plan
/// Called by Subscriptions microservice after successful payment
/// </summary>
public record UpdateOwnerPlanResource(
    int UserId,
    int PlanId,
    int MaxUnits
);
