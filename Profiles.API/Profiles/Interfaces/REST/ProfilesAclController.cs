using OsitoPolar.Profiles.Service.Shared.Infrastructure.Pipeline.Middleware;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Tokens.JWT.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using OsitoPolar.Profiles.Service.Domain.Repositories;

namespace OsitoPolar.Profiles.Service.Interfaces.REST;

/// <summary>
/// ACL Controller for Profiles Service
/// Provides endpoints for inter-service communication (Analytics, IAM, etc.)
/// </summary>
[RequireRoles(Roles.Service, Roles.Admin)] // internal service-to-service only
[ApiController]
[Route("api/v1/profiles/acl")]
[SwaggerTag("ACL Endpoints - Inter-service Communication")]
public class ProfilesAclController : ControllerBase
{
    private readonly IOwnerRepository _ownerRepository;
    private readonly IRenterProviderRepository _providerRepository;
    private readonly ILogger<ProfilesAclController> _logger;

    public ProfilesAclController(
        IOwnerRepository ownerRepository,
        IRenterProviderRepository providerRepository,
        ILogger<ProfilesAclController> logger)
    {
        _ownerRepository = ownerRepository;
        _providerRepository = providerRepository;
        _logger = logger;
    }

    /// <summary>
    /// Get total count of all users (Owners + Providers + Technicians)
    /// </summary>
    [HttpGet("stats/total-users")]
    [SwaggerOperation(
        Summary = "Get total users count",
        Description = "Returns total count of all users (called by Analytics Service)")]
    [SwaggerResponse(200, "User count retrieved successfully")]
    public async Task<IActionResult> GetTotalUsersCount()
    {
        try
        {
            _logger.LogInformation("ACL: Fetching total users count");
            var owners = await _ownerRepository.ListAsync();
            var providers = await _providerRepository.ListAsync();

            // Assuming each profile = 1 user
            var totalCount = owners.Count() + providers.Count();

            return Ok(new { Count = totalCount });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching total users count");
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Get total count of Owners
    /// </summary>
    [HttpGet("stats/total-owners")]
    [SwaggerOperation(
        Summary = "Get total owners count",
        Description = "Returns total count of Owner profiles (called by Analytics Service)")]
    [SwaggerResponse(200, "Owner count retrieved successfully")]
    public async Task<IActionResult> GetTotalOwnersCount()
    {
        try
        {
            _logger.LogInformation("ACL: Fetching total owners count");
            var owners = await _ownerRepository.ListAsync();
            return Ok(new { Count = owners.Count() });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching total owners count");
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Get total count of RenterProviders
    /// </summary>
    [HttpGet("stats/total-providers")]
    [SwaggerOperation(
        Summary = "Get total providers count",
        Description = "Returns total count of RenterProvider profiles (called by Analytics Service)")]
    [SwaggerResponse(200, "Provider count retrieved successfully")]
    public async Task<IActionResult> GetTotalProvidersCount()
    {
        try
        {
            _logger.LogInformation("ACL: Fetching total providers count");
            var providers = await _providerRepository.ListAsync();
            return Ok(new { Count = providers.Count() });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching total providers count");
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Get total count of Technicians
    /// </summary>
    [HttpGet("stats/total-technicians")]
    [SwaggerOperation(
        Summary = "Get total technicians count",
        Description = "Returns total count of Technician profiles (called by Analytics Service)")]
    [SwaggerResponse(200, "Technician count retrieved successfully")]
    public async Task<IActionResult> GetTotalTechniciansCount()
    {
        try
        {
            _logger.LogInformation("ACL: Fetching total technicians count");
            // TODO: Add technician repository when available
            // For now return 0
            return Ok(new { Count = 0 });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching total technicians count");
            return StatusCode(500, new { message = "Internal server error" });
        }
    }
}
