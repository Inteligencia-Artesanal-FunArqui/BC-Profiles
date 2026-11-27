using OsitoPolar.Profiles.Service.Shared.Infrastructure.Pipeline.Middleware;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Tokens.JWT.Services;
using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using OsitoPolar.Profiles.Service.Domain.Model.Aggregates;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Interfaces.REST.Resources;
using OsitoPolar.Profiles.Service.Shared.Domain.Repositories;
using Swashbuckle.AspNetCore.Annotations;
using MassTransit;
using OsitoPolar.Shared.Events.Events;

namespace OsitoPolar.Profiles.Service.Interfaces.REST;

[ApiController]
[Route("api/v1/profiles/[controller]")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Available Owner Endpoints - For IAM Service integration")]
public class OwnersController(
    IOwnerRepository ownerRepository,
    IUnitOfWork unitOfWork,
    ILogger<OwnersController> logger,
    IPublishEndpoint publishEndpoint)
    : ControllerBase
{
    [RequireRoles(Roles.Service, Roles.Admin)]
    [HttpPost]
    [SwaggerOperation("Create Owner", "Create a new Owner profile (called by IAM Service during user registration).", OperationId = "CreateOwner")]
    [SwaggerResponse(201, "The owner was created.", typeof(OwnerResource))]
    [SwaggerResponse(400, "The owner was not created.")]
    [SwaggerResponse(409, "An owner with this UserId already exists.")]
    public async Task<IActionResult> CreateOwner(CreateOwnerResource resource)
    {
        try
        {
            logger.LogInformation("Creating Owner for UserId: {UserId}", resource.UserId);

            // Check if owner already exists for this user
            var existingOwner = await ownerRepository.FindByUserIdAsync(resource.UserId);
            if (existingOwner != null)
            {
                logger.LogWarning("Owner already exists for UserId: {UserId}", resource.UserId);
                return Conflict(new { message = "Owner already exists for this user" });
            }

            // Create new owner
            var owner = new Owner(
                userId: resource.UserId,
                firstName: resource.FirstName,
                lastName: resource.LastName,
                email: resource.Email,
                street: resource.Street,
                number: resource.Number,
                city: resource.City,
                postalCode: resource.PostalCode,
                country: resource.Country,
                planId: resource.PlanId,
                maxUnits: resource.MaxUnits
            );

            await ownerRepository.AddAsync(owner);
            await unitOfWork.CompleteAsync();

            logger.LogInformation("Owner created successfully with ID: {OwnerId} for UserId: {UserId}",
                owner.Id, resource.UserId);

            // Publish OwnerCreatedEvent to RabbitMQ
            try
            {
                var ownerCreatedEvent = new OwnerCreatedEvent
                {
                    OwnerId = owner.Id,
                    UserId = owner.UserId,
                    FullName = owner.FullName,
                    Email = owner.EmailAddress,
                    PhoneNumber = string.Empty, // Owner entity doesn't have phone number
                    PlanId = owner.PlanId,
                    CreatedAt = DateTime.UtcNow
                };

                await publishEndpoint.Publish(ownerCreatedEvent);
                logger.LogInformation("Published OwnerCreatedEvent for OwnerId={OwnerId}", owner.Id);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to publish OwnerCreatedEvent for OwnerId={OwnerId}", owner.Id);
                // Don't fail the creation if event publishing fails
            }

            var ownerResource = new OwnerResource(
                owner.Id,
                owner.UserId,
                owner.FullName,
                owner.EmailAddress,
                owner.StreetAddress,
                owner.Balance,
                owner.PlanId,
                owner.MaxUnits
            );

            return CreatedAtAction(nameof(GetOwnerById), new { id = owner.Id }, ownerResource);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to create Owner for UserId: {UserId}", resource.UserId);
            return BadRequest(new { message = "Failed to create owner", error = ex.Message });
        }
    }

    [HttpGet("{id:int}")]
    [SwaggerOperation("Get Owner by Id", "Get an owner profile by its unique identifier.", OperationId = "GetOwnerById")]
    [SwaggerResponse(200, "The owner was found and returned.", typeof(OwnerResource))]
    [SwaggerResponse(404, "The owner was not found.")]
    public async Task<IActionResult> GetOwnerById(int id)
    {
        try
        {
            logger.LogInformation("Fetching Owner by ID: {OwnerId}", id);

            var owner = await ownerRepository.FindByIdAsync(id);
            if (owner == null)
            {
                logger.LogWarning("Owner not found with ID: {OwnerId}", id);
                return NotFound(new { message = "Owner not found" });
            }

            var ownerResource = new OwnerResource(
                owner.Id,
                owner.UserId,
                owner.FullName,
                owner.EmailAddress,
                owner.StreetAddress,
                owner.Balance,
                owner.PlanId,
                owner.MaxUnits
            );

            return Ok(ownerResource);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching Owner by ID: {OwnerId}", id);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }

    [HttpGet("by-user/{userId:int}")]
    [SwaggerOperation("Get Owner by User ID", "Get an owner profile by the associated IAM User ID.", OperationId = "GetOwnerByUserId")]
    [SwaggerResponse(200, "The owner was found and returned.", typeof(OwnerResource))]
    [SwaggerResponse(404, "The owner was not found.")]
    public async Task<IActionResult> GetOwnerByUserId(int userId)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;

        try
        {
            logger.LogInformation("Fetching Owner by UserId: {UserId}", userId);

            var owner = await ownerRepository.FindByUserIdAsync(userId);
            if (owner == null)
            {
                logger.LogWarning("Owner not found for UserId: {UserId}", userId);
                return NotFound(new { message = "Owner not found for this user" });
            }

            var ownerResource = new OwnerResource(
                owner.Id,
                owner.UserId,
                owner.FullName,
                owner.EmailAddress,
                owner.StreetAddress,
                owner.Balance,
                owner.PlanId,
                owner.MaxUnits
            );

            return Ok(ownerResource);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching Owner by UserId: {UserId}", userId);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }

    [RequireRoles(Roles.Service, Roles.Admin)]
    [HttpGet]
    [SwaggerOperation("Get All Owners", "Get all owner profiles.", OperationId = "GetAllOwners")]
    [SwaggerResponse(200, "The owners were found and returned.", typeof(IEnumerable<OwnerResource>))]
    public async Task<IActionResult> GetAllOwners()
    {
        try
        {
            logger.LogInformation("Fetching all Owners");

            var owners = await ownerRepository.ListAsync();
            var ownerResources = owners.Select(o => new OwnerResource(
                o.Id,
                o.UserId,
                o.FullName,
                o.EmailAddress,
                o.StreetAddress,
                o.Balance,
                o.PlanId,
                o.MaxUnits
            ));

            return Ok(ownerResources);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching all Owners");
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }

    [HttpGet("auth/{userId:int}")]
    [SwaggerOperation("Get Owner Auth Data", "Get owner authentication data by User ID (for IAM Service).", OperationId = "GetOwnerAuthData")]
    [SwaggerResponse(200, "The owner auth data was found and returned.", typeof(OwnerAuthResource))]
    [SwaggerResponse(404, "The owner was not found.")]
    public async Task<IActionResult> GetOwnerAuthData(int userId)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;

        try
        {
            logger.LogInformation("Fetching Owner auth data for UserId: {UserId}", userId);

            var owner = await ownerRepository.FindByUserIdAsync(userId);
            if (owner == null)
            {
                logger.LogWarning("Owner not found for UserId: {UserId}", userId);
                return NotFound(new { message = "Owner not found for this user" });
            }

            var authResource = new OwnerAuthResource(
                owner.Id,
                owner.Balance,
                owner.PlanId,
                owner.MaxUnits
            );

            return Ok(authResource);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching Owner auth data for UserId: {UserId}", userId);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }

    [RequireRoles(Roles.Service, Roles.Admin)]
    [HttpPost("update-plan")]
    [SwaggerOperation("Update Owner Plan", "Update owner's subscription plan (called by Subscriptions Service after successful payment).", OperationId = "UpdateOwnerPlan")]
    [SwaggerResponse(200, "The owner plan was updated successfully.", typeof(OwnerResource))]
    [SwaggerResponse(404, "The owner was not found.")]
    [SwaggerResponse(400, "The request was invalid.")]
    public async Task<IActionResult> UpdateOwnerPlan([FromBody] UpdateOwnerPlanResource resource)
    {
        try
        {
            logger.LogInformation(
                "Updating Owner plan for UserId: {UserId} to PlanId: {PlanId} with MaxUnits: {MaxUnits}",
                resource.UserId, resource.PlanId, resource.MaxUnits);

            // Find owner by user ID
            var owner = await ownerRepository.FindByUserIdAsync(resource.UserId);
            if (owner == null)
            {
                logger.LogWarning("Owner not found for UserId: {UserId}", resource.UserId);
                return NotFound(new { message = "Owner not found for this user" });
            }

            // Update the plan using the domain method
            owner.UpdatePlan(resource.PlanId, resource.MaxUnits);

            // Save changes
            ownerRepository.Update(owner);
            await unitOfWork.CompleteAsync();

            logger.LogInformation(
                "Owner plan updated successfully. OwnerId: {OwnerId}, UserId: {UserId}, PlanId: {PlanId}, MaxUnits: {MaxUnits}",
                owner.Id, resource.UserId, resource.PlanId, resource.MaxUnits);

            // Return updated owner resource
            var ownerResource = new OwnerResource(
                owner.Id,
                owner.UserId,
                owner.FullName,
                owner.EmailAddress,
                owner.StreetAddress,
                owner.Balance,
                owner.PlanId,
                owner.MaxUnits
            );

            return Ok(ownerResource);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating Owner plan for UserId: {UserId}", resource.UserId);
            return BadRequest(new { message = "Failed to update owner plan", error = ex.Message });
        }
    }
}
