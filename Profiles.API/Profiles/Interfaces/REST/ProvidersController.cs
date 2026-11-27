using OsitoPolar.Profiles.Service.Shared.Infrastructure.Pipeline.Middleware;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Tokens.JWT.Services;
using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using OsitoPolar.Profiles.Service.Domain.Model.Aggregates;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Interfaces.REST.Resources;
using OsitoPolar.Profiles.Service.Shared.Domain.Repositories;
using Swashbuckle.AspNetCore.Annotations;

namespace OsitoPolar.Profiles.Service.Interfaces.REST;

[ApiController]
[Route("api/v1/profiles/[controller]")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Available Provider Endpoints - For IAM Service integration")]
public class ProvidersController(
    IRenterProviderRepository renterProviderRepository,
    IUnitOfWork unitOfWork,
    ILogger<ProvidersController> logger)
    : ControllerBase
{
    [RequireRoles(Roles.Service, Roles.Admin)]
    [HttpPost]
    [SwaggerOperation("Create Provider", "Create a new Provider profile (called by IAM Service during user registration).", OperationId = "CreateProvider")]
    [SwaggerResponse(201, "The provider was created.", typeof(ProviderResource))]
    [SwaggerResponse(400, "The provider was not created.")]
    [SwaggerResponse(409, "A provider with this UserId already exists.")]
    public async Task<IActionResult> CreateProvider(CreateProviderResource resource)
    {
        try
        {
            logger.LogInformation("Creating Provider for UserId: {UserId}", resource.UserId);

            // Check if provider already exists for this user
            var existingProvider = await renterProviderRepository.FindByUserIdAsync(resource.UserId);
            if (existingProvider != null)
            {
                logger.LogWarning("Provider already exists for UserId: {UserId}", resource.UserId);
                return Conflict(new { message = "Provider already exists for this user" });
            }

            // Create new provider
            var provider = new RenterProvider(
                userId: resource.UserId,
                companyName: resource.CompanyName,
                contactFirstName: resource.ContactFirstName,
                contactLastName: resource.ContactLastName,
                email: resource.Email,
                street: resource.Street,
                number: resource.Number,
                city: resource.City,
                postalCode: resource.PostalCode,
                country: resource.Country,
                planId: resource.PlanId,
                maxClients: resource.MaxClients,
                taxId: resource.TaxId
            );

            await renterProviderRepository.AddAsync(provider);
            await unitOfWork.CompleteAsync();

            logger.LogInformation("Provider created successfully with ID: {ProviderId} for UserId: {UserId}",
                provider.Id, resource.UserId);

            var providerResource = new ProviderResource(
                provider.Id,
                provider.UserId,
                provider.CompanyName,
                provider.FullName,
                provider.EmailAddress,
                provider.StreetAddress,
                provider.Balance,
                provider.PlanId,
                provider.MaxClients,
                provider.TaxId
            );

            return CreatedAtAction(nameof(GetProviderById), new { id = provider.Id }, providerResource);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to create Provider for UserId: {UserId}", resource.UserId);
            return BadRequest(new { message = "Failed to create provider", error = ex.Message });
        }
    }

    [HttpGet("{id:int}")]
    [SwaggerOperation("Get Provider by Id", "Get a provider profile by its unique identifier.", OperationId = "GetProviderById")]
    [SwaggerResponse(200, "The provider was found and returned.", typeof(ProviderResource))]
    [SwaggerResponse(404, "The provider was not found.")]
    public async Task<IActionResult> GetProviderById(int id)
    {
        try
        {
            logger.LogInformation("Fetching Provider by ID: {ProviderId}", id);

            var provider = await renterProviderRepository.FindByIdAsync(id);
            if (provider == null)
            {
                logger.LogWarning("Provider not found with ID: {ProviderId}", id);
                return NotFound(new { message = "Provider not found" });
            }

            var providerResource = new ProviderResource(
                provider.Id,
                provider.UserId,
                provider.CompanyName,
                provider.FullName,
                provider.EmailAddress,
                provider.StreetAddress,
                provider.Balance,
                provider.PlanId,
                provider.MaxClients,
                provider.TaxId
            );

            return Ok(providerResource);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching Provider by ID: {ProviderId}", id);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }

    [HttpGet("by-user/{userId:int}")]
    [SwaggerOperation("Get Provider by User ID", "Get a provider profile by the associated IAM User ID.", OperationId = "GetProviderByUserId")]
    [SwaggerResponse(200, "The provider was found and returned.", typeof(ProviderResource))]
    [SwaggerResponse(404, "The provider was not found.")]
    public async Task<IActionResult> GetProviderByUserId(int userId)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;

        try
        {
            logger.LogInformation("Fetching Provider by UserId: {UserId}", userId);

            var provider = await renterProviderRepository.FindByUserIdAsync(userId);
            if (provider == null)
            {
                logger.LogWarning("Provider not found for UserId: {UserId}", userId);
                return NotFound(new { message = "Provider not found for this user" });
            }

            var providerResource = new ProviderResource(
                provider.Id,
                provider.UserId,
                provider.CompanyName,
                provider.FullName,
                provider.EmailAddress,
                provider.StreetAddress,
                provider.Balance,
                provider.PlanId,
                provider.MaxClients,
                provider.TaxId
            );

            return Ok(providerResource);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching Provider by UserId: {UserId}", userId);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }

    [RequireRoles(Roles.Service, Roles.Admin)]
    [HttpGet]
    [SwaggerOperation("Get All Providers", "Get all provider profiles.", OperationId = "GetAllProviders")]
    [SwaggerResponse(200, "The providers were found and returned.", typeof(IEnumerable<ProviderResource>))]
    public async Task<IActionResult> GetAllProviders()
    {
        try
        {
            logger.LogInformation("Fetching all Providers");

            var providers = await renterProviderRepository.ListAsync();
            var providerResources = providers.Select(p => new ProviderResource(
                p.Id,
                p.UserId,
                p.CompanyName,
                p.FullName,
                p.EmailAddress,
                p.StreetAddress,
                p.Balance,
                p.PlanId,
                p.MaxClients,
                p.TaxId
            ));

            return Ok(providerResources);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching all Providers");
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }

    [HttpGet("auth/{userId:int}")]
    [SwaggerOperation("Get Provider Auth Data", "Get provider authentication data by User ID (for IAM Service).", OperationId = "GetProviderAuthData")]
    [SwaggerResponse(200, "The provider auth data was found and returned.", typeof(ProviderAuthResource))]
    [SwaggerResponse(404, "The provider was not found.")]
    public async Task<IActionResult> GetProviderAuthData(int userId)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;

        try
        {
            logger.LogInformation("Fetching Provider auth data for UserId: {UserId}", userId);

            var provider = await renterProviderRepository.FindByUserIdAsync(userId);
            if (provider == null)
            {
                logger.LogWarning("Provider not found for UserId: {UserId}", userId);
                return NotFound(new { message = "Provider not found for this user" });
            }

            var authResource = new ProviderAuthResource(
                provider.Id,
                provider.Balance,
                provider.PlanId,
                provider.MaxClients,
                provider.CompanyName
            );

            return Ok(authResource);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching Provider auth data for UserId: {UserId}", userId);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }
}
