using MassTransit;
using MassTransit.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.Profiles.Service.Application.EventHandlers;
using OsitoPolar.Profiles.Service.Domain.Model.Aggregates;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.Profiles.Service.Interfaces.REST.Controllers;
using OsitoPolar.Profiles.Service.Shared.Domain.Model;
using OsitoPolar.Profiles.Service.Shared.Domain.Repositories;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Inbox;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.Profiles.Service.Shared.Interfaces.ACL;
using OsitoPolar.Shared.Events.Events;
using Xunit;

namespace Profiles.Tests;

public class ConsistencyTests : IAsyncLifetime
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private ServiceProvider _sp = null!;
    private ITestHarness _harness = null!;

    public async Task InitializeAsync()
    {
        _conn.Open();
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddHttpClient();
        s.AddDbContext<ProfilesDbContext>(o => o.UseSqlite(_conn));
        s.AddScoped<DbContext>(p => p.GetRequiredService<ProfilesDbContext>());
        s.AddScoped<IRenterProviderRepository, RenterProviderRepository>();
        s.AddScoped<IUnitOfWork, UnitOfWork>();
        s.AddScoped<IInbox, EfInbox>();
        s.AddSingleton<INotificationsContextFacade>(new FakeNotifications());
        s.AddMassTransitTestHarness(x =>
        {
            x.AddConsumer<ServicePaymentCompletedEventConsumer>();
            x.AddConsumer<EquipmentRentalCompletedEventConsumer>();
            x.AddConsumer<UserRegisteredEventConsumer>();
        });
        _sp = s.BuildServiceProvider(true);
        using (var scope = _sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ProfilesDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Set<RenterProvider>().Add(NewProvider(userId: 50));
            await db.SaveChangesAsync();
        }
        _harness = _sp.GetRequiredService<ITestHarness>();
        await _harness.Start();
    }

    public async Task DisposeAsync()
    {
        await _harness.Stop();
        await _sp.DisposeAsync();
        _conn.Dispose();
    }

    private static RenterProvider NewProvider(int userId) =>
        new(userId, "ACME", "A", "B", $"p{userId}@x.io", "s", "1", "c", "0", "PE", 1, 5);

    private async Task<decimal> Balance(int userId = 50)
    {
        using var scope = _sp.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<ProfilesDbContext>().Set<RenterProvider>().SingleAsync(p => p.UserId == userId)).Balance;
    }

    private static ServicePaymentCompletedEvent PaymentEvent(string session = "cs_1") => new()
    {
        ServicePaymentId = 1, WorkOrderId = 9, OwnerId = 2, ProviderId = 1, TotalAmount = 100, PlatformFee = 15,
        ProviderAmount = 85, StripeSessionId = session
    };

    [Fact]
    public async Task ServicePaymentCompleted_DeliveredTwice_CreditsOnce()
    {
        await _harness.Bus.Publish(PaymentEvent());
        await _harness.Bus.Publish(PaymentEvent());
        Assert.True(await _harness.Consumed.SelectAsync<ServicePaymentCompletedEvent>().Count() >= 2 ||
                    await WaitConsumed<ServicePaymentCompletedEvent>(2));
        Assert.Equal(85m, await Balance());
    }

    [Fact]
    public async Task ServicePaymentCompleted_DifferentSessions_BothCredit()
    {
        await _harness.Bus.Publish(PaymentEvent("cs_a"));
        await _harness.Bus.Publish(PaymentEvent("cs_b"));
        await WaitConsumed<ServicePaymentCompletedEvent>(2);
        Assert.Equal(170m, await Balance());
    }

    [Fact]
    public async Task EquipmentRentalCompleted_DeliveredTwice_CreditsOnce()
    {
        var ev = new EquipmentRentalCompletedEvent
        {
            EquipmentId = 5, OwnerId = 2, ProviderId = 1, RentalDurationMonths = 2, MonthlyFee = 100, TotalAmount = 200,
            PlatformFee = 30, ProviderAmount = 170, StripeSessionId = "cs_rent"
        };
        await _harness.Bus.Publish(ev);
        await _harness.Bus.Publish(ev);
        await WaitConsumed<EquipmentRentalCompletedEvent>(2);
        Assert.Equal(170m, await Balance());
    }

    [Fact]
    public async Task UserRegistered_DeliveredTwice_IsRecordedOnce()
    {
        var ev = new UserRegisteredEvent { UserId = 77, Username = "u", Role = "Owner" };
        await _harness.Bus.Publish(ev);
        await _harness.Bus.Publish(ev);
        await WaitConsumed<UserRegisteredEvent>(2);
        using var scope = _sp.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<ProfilesDbContext>().Set<ProcessedMessage>().CountAsync(m => m.Consumer == "UserRegistered"));
    }

    private async Task<bool> WaitConsumed<T>(int count) where T : class
    {
        for (var i = 0; i < 50; i++)
        {
            var n = 0;
            await foreach (var _ in _harness.Consumed.SelectAsync<T>()) n++;
            if (n >= count) { await Task.Delay(100); return true; }
            await Task.Delay(100);
        }
        return false;
    }

    [Fact]
    public async Task TwoConcurrentBalanceWrites_SecondOneConflicts()
    {
        var opts = new DbContextOptionsBuilder<ProfilesDbContext>().UseSqlite(_conn).Options;
        using var a = new ProfilesDbContext(opts);
        using var b = new ProfilesDbContext(opts);
        var pa = await a.Set<RenterProvider>().FirstAsync();
        var pb = await b.Set<RenterProvider>().FirstAsync();
        pa.RecordServiceRevenue(10, "x");
        pb.RecordServiceRevenue(10, "y");
        await a.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
    }

    [Fact]
    public async Task Withdrawal_DeductsBalance_AndConflictBecomes409()
    {
        using (var scope = _sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ProfilesDbContext>();
            (await db.Set<RenterProvider>().FirstAsync()).RecordServiceRevenue(100, "seed");
            await db.SaveChangesAsync();
        }
        using var s2 = _sp.CreateScope();
        var c = Controller(s2.ServiceProvider);
        var ok = await c.RequestWithdrawal(new WithdrawalRequest { UserId = 50, Amount = 40 });
        Assert.Equal(200, (ok as ObjectResult)?.StatusCode ?? 200);
        Assert.Equal(60m, await Balance());

        // stale write: someone else changes the row between load and save
        using var s3 = _sp.CreateScope();
        var c3 = Controller(s3.ServiceProvider, beforeSave: () =>
        {
            using var other = _sp.CreateScope();
            var db = other.ServiceProvider.GetRequiredService<ProfilesDbContext>();
            var p = db.Set<RenterProvider>().First();
            p.RecordServiceRevenue(1, "race");
            db.SaveChanges();
        });
        var r = await c3.RequestWithdrawal(new WithdrawalRequest { UserId = 50, Amount = 20 });
        Assert.Equal(409, (r as ObjectResult)?.StatusCode);
    }

    private ProviderWithdrawalsController Controller(IServiceProvider sp, Action? beforeSave = null)
    {
        var repo = sp.GetRequiredService<IRenterProviderRepository>();
        IUnitOfWork uow = beforeSave == null ? sp.GetRequiredService<IUnitOfWork>() : new HookedUow(sp.GetRequiredService<IUnitOfWork>(), beforeSave);
        var c = new ProviderWithdrawalsController(repo, uow, new FakeNotifications(), NullLogger<ProviderWithdrawalsController>.Instance);
        var http = new DefaultHttpContext();
        http.Items["User"] = new User(50, "", "") { Role = "provider" };
        c.ControllerContext = new ControllerContext { HttpContext = http };
        return c;
    }

    private sealed class HookedUow(IUnitOfWork inner, Action hook) : IUnitOfWork
    {
        public Task CompleteAsync() { hook(); return inner.CompleteAsync(); }
    }

    private sealed class FakeNotifications : INotificationsContextFacade
    {
        public Task NotifyProfileCreatedAsync(string email, string name) => Task.CompletedTask;
        public Task NotifyProfileUpdatedAsync(string email, string name) => Task.CompletedTask;
        public Task CreateInAppNotificationAsync(int userId, string title, string message) => Task.CompletedTask;
    }
}
