using OsitoPolar.Profiles.Service.Shared.Infrastructure.Pipeline.Middleware;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Tokens.JWT.Services;
using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Shared.Domain.Repositories;
using OsitoPolar.Profiles.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.Profiles.Service.Interfaces.REST.Controllers;

/// <summary>
/// Controller for provider withdrawal/payout requests
/// </summary>
[ApiController]
[Route("api/v1/provider-withdrawals")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Provider Withdrawals (Cash Out Balance)")]
public class ProviderWithdrawalsController : ControllerBase
{
    private readonly IRenterProviderRepository _providerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationsContextFacade _notificationsFacade;
    private readonly ILogger<ProviderWithdrawalsController> _logger;

    // Minimum withdrawal amount
    private const decimal MINIMUM_WITHDRAWAL = 10.00m;

    public ProviderWithdrawalsController(
        IRenterProviderRepository providerRepository,
        IUnitOfWork unitOfWork,
        INotificationsContextFacade notificationsFacade,
        ILogger<ProviderWithdrawalsController> logger)
    {
        _providerRepository = providerRepository;
        _unitOfWork = unitOfWork;
        _notificationsFacade = notificationsFacade;
        _logger = logger;
    }

    /// <summary>
    /// Request withdrawal of provider balance
    /// </summary>
    [HttpPost("request")]
    [SwaggerOperation(
        Summary = "Request Withdrawal",
        Description = "Provider requests to withdraw (cash out) their available balance",
        OperationId = "RequestWithdrawal")]
    [SwaggerResponse(StatusCodes.Status200OK, "Withdrawal request created")]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid request or insufficient balance")]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "Only providers can request withdrawals")]
    public async Task<IActionResult> RequestWithdrawal([FromBody] WithdrawalRequest request)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(request.UserId);
        if (denied != null) return denied;

        var userId = HttpContext.GetCaller()!.IsPrivileged() && request.UserId > 0 ? request.UserId : HttpContext.GetCaller()!.Id;

        try
        {
            // Get provider by user ID (passed in request for microservices architecture)
            var provider = await _providerRepository.FindByUserIdAsync(userId);
            if (provider == null)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Only providers can request withdrawals" });

            _logger.LogInformation("Provider {ProviderId} requesting withdrawal of ${Amount}",
                provider.Id, request.Amount);

            // Validate withdrawal amount
            if (request.Amount < MINIMUM_WITHDRAWAL)
                return BadRequest(new
                {
                    message = $"Minimum withdrawal amount is ${MINIMUM_WITHDRAWAL}",
                    minimumAmount = MINIMUM_WITHDRAWAL
                });

            if (request.Amount > provider.Balance)
                return BadRequest(new
                {
                    message = "Insufficient balance",
                    requestedAmount = request.Amount,
                    availableBalance = provider.Balance
                });

            // Process withdrawal (deduct from balance)
            var newBalance = provider.Balance - request.Amount;

            // Record the withdrawal transaction
            provider.RecordWithdrawal(request.Amount);
            _providerRepository.Update(provider);
            try
            {
                await _unitOfWork.CompleteAsync();
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
            {
                // someone changed the balance between our read and write
                return Conflict(new ProblemDetails
                {
                    Status = 409, Title = "Conflict",
                    Detail = "The balance changed while processing the withdrawal. Retry."
                });
            }

            _logger.LogInformation(
                "Withdrawal processed for provider {ProviderId}. Amount: ${Amount}, New balance: ${Balance}",
                provider.Id, request.Amount, newBalance);

            // Generate notification using Facade
            await _notificationsFacade.CreateInAppNotificationAsync(
                provider.UserId,
                "Withdrawal Processed",
                $"Your withdrawal of ${request.Amount:F2} has been processed and will be sent to your account.");

            return Ok(new
            {
                success = true,
                message = "Withdrawal request processed successfully",
                withdrawal = new
                {
                    amount = request.Amount,
                    previousBalance = provider.Balance + request.Amount,
                    newBalance,
                    paymentMethod = request.PaymentMethod ?? "default",
                    status = "completed",
                    processedAt = DateTime.UtcNow,
                    estimatedArrival = "3-5 business days"
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing withdrawal request");
            return BadRequest(new { message = "The request could not be completed." });
        }
    }

    /// <summary>
    /// Get provider balance information
    /// </summary>
    [HttpGet("balance/{userId:int}")]
    [SwaggerOperation(
        Summary = "Get Provider Balance",
        Description = "Returns current balance and withdrawal information for the provider",
        OperationId = "GetProviderBalance")]
    [SwaggerResponse(StatusCodes.Status200OK, "Balance retrieved")]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "Only providers can view balance")]
    public async Task<IActionResult> GetProviderBalance(int userId)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;

        try
        {
            var provider = await _providerRepository.FindByUserIdAsync(userId);
            if (provider == null)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Only providers can view balance" });

            return Ok(new
            {
                providerId = provider.Id,
                companyName = provider.CompanyName,
                currentBalance = provider.Balance,
                availableForWithdrawal = provider.Balance,
                minimumWithdrawal = MINIMUM_WITHDRAWAL,
                canWithdraw = provider.Balance >= MINIMUM_WITHDRAWAL
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting provider balance");
            return BadRequest(new { message = "The request could not be completed." });
        }
    }
}

/// <summary>
/// Withdrawal request model
/// </summary>
public record WithdrawalRequest
{
    /// <summary>
    /// User ID of the provider
    /// </summary>
    public int UserId { get; init; }

    /// <summary>
    /// Amount to withdraw (must be >= minimum)
    /// </summary>
    public decimal Amount { get; init; }

    /// <summary>
    /// Optional payment method identifier (bank account, card, etc.)
    /// </summary>
    public string? PaymentMethod { get; init; }
}
