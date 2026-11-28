using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.Profiles.Service.Interfaces.REST;
using OsitoPolar.Profiles.Service.Interfaces.REST.Controllers;
using OsitoPolar.Profiles.Service.Shared.Domain.Model;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Pipeline.Middleware;
using Xunit;

namespace Profiles.Tests;

public class IdentityTests
{
    private static T As<T>(T c, int id, string role) where T : ControllerBase
    {
        var http = new DefaultHttpContext();
        http.Items["User"] = new User(id, "", "") { Role = role };
        c.ControllerContext = new ControllerContext { HttpContext = http };
        return c;
    }

    private static int? Status(IActionResult r) => (r as ObjectResult)?.StatusCode;

    private static ProviderWithdrawalsController Withdrawals(int id, string role) =>
        As(new ProviderWithdrawalsController(null!, null!, null!, NullLogger<ProviderWithdrawalsController>.Instance), id, role);

    [Fact]
    public async Task Withdrawal_ForOtherUser_Returns403() =>
        Assert.Equal(403, Status(await Withdrawals(5, "provider").RequestWithdrawal(new WithdrawalRequest { UserId = 6 })));

    [Fact]
    public async Task Balance_ForOtherUser_Returns403() =>
        Assert.Equal(403, Status(await Withdrawals(5, "provider").GetProviderBalance(6)));

    [Fact]
    public async Task OwnerByUserId_ForOtherUser_Returns403()
    {
        var c = As(new OwnersController(null!, null!, NullLogger<OwnersController>.Instance, null!), 5, "owner");
        Assert.Equal(403, Status(await c.GetOwnerByUserId(6)));
    }

    [Fact]
    public async Task ProviderByUserId_ForOtherUser_Returns403()
    {
        var c = As(new ProvidersController(null!, null!, NullLogger<ProvidersController>.Instance), 5, "provider");
        Assert.Equal(403, Status(await c.GetProviderByUserId(6)));
    }

    private static bool HasRoles(MemberInfo m) => m.GetCustomAttributes<RequireRolesAttribute>().Any();

    [Fact] public void AclController_IsInternalOnly() => Assert.True(HasRoles(typeof(ProfilesAclController)));
    [Fact] public void CreateOwner_IsInternalOnly() => Assert.True(HasRoles(typeof(OwnersController).GetMethod("CreateOwner")!));
    [Fact] public void CreateProvider_IsInternalOnly() => Assert.True(HasRoles(typeof(ProvidersController).GetMethod("CreateProvider")!));
    [Fact] public void ListOwners_IsPrivileged() => Assert.True(HasRoles(typeof(OwnersController).GetMethod("GetAllOwners")!));
    [Fact] public void ListProviders_IsPrivileged() => Assert.True(HasRoles(typeof(ProvidersController).GetMethod("GetAllProviders")!));
    [Fact] public void UpdateOwnerPlan_IsInternalOnly() => Assert.True(HasRoles(typeof(OwnersController).GetMethod("UpdateOwnerPlan")!));
}
