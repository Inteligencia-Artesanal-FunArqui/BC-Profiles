using OsitoPolar.Shared.Resilience;
using OsitoPolar.Shared.Health;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Domain.Services;
using OsitoPolar.Profiles.Service.Application.Internal.CommandServices;
using OsitoPolar.Profiles.Service.Application.Internal.QueryServices;
using OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.Profiles.Service.Shared.Domain.Repositories;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Interfaces.ASP.Configuration;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Tokens.JWT.Configuration;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Tokens.JWT.Services;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Pipeline.Middleware.Extensions;
using OsitoPolar.Profiles.Service.Shared.Interfaces.ACL;
using OsitoPolar.Profiles.Service.Application.ACL.Services;
using MassTransit;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// CORS Configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllPolicy",
        policy => policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader()
            .WithExposedHeaders("Retry-After"));
});

// Database Configuration
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings__DefaultConnection is not configured (set it via environment).");

builder.Services.AddDbContext<ProfilesDbContext>(options =>
{
    if (connectionString != null)
    {
        // Use a fixed MySQL version (8.0) to avoid AutoDetect connection issues
        options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 40)))
            .EnableSensitiveDataLogging()
            .EnableDetailedErrors();
    }
});

// Dependency Injection - Repositories
builder.Services.AddScoped<IProfileRepository, ProfileRepository>();
builder.Services.AddScoped<IOwnerRepository, OwnerRepository>();
builder.Services.AddScoped<IRenterProviderRepository, RenterProviderRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<OsitoPolar.Profiles.Service.Shared.Infrastructure.Inbox.IInbox, OsitoPolar.Profiles.Service.Shared.Infrastructure.Inbox.EfInbox>();
OsitoPolar.Profiles.Service.Shared.Infrastructure.Idempotency.IdempotencyExtensions.AddIdempotency(builder.Services);

// Register ProfilesDbContext as DbContext for UnitOfWork
builder.Services.AddScoped<DbContext>(provider => provider.GetRequiredService<ProfilesDbContext>());

// JWT Token Configuration - Must use same secret as IAM Service
builder.Services.Configure<TokenSettings>(builder.Configuration.GetSection("TokenSettings"));
if (string.IsNullOrWhiteSpace(builder.Configuration["TokenSettings:Secret"]))
    throw new InvalidOperationException("TokenSettings__Secret is not configured (set it via environment).");
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddTransient<ServiceTokenHandler>();

// Dependency Injection - Services
builder.Services.AddScoped<IProfileCommandService, ProfileCommandService>();
builder.Services.AddScoped<IProfileQueryService, ProfileQueryService>();

// Dependency Injection - ACL Facade (para que otros servicios llamen a Profiles)
builder.Services.AddScoped<OsitoPolar.Profiles.Service.Interfaces.ACL.IProfilesContextFacade,
    OsitoPolar.Profiles.Service.Application.ACL.ProfilesContextFacade>();

// ===========================
// FASE 2: HTTP Facades for Microservices Communication
// ===========================
// Notifications Service - for sending profile notifications
builder.Services.AddHttpClient<INotificationsContextFacade, NotificationsHttpFacade>(client =>
{
    var notificationsUrl = builder.Configuration["ServiceUrls:NotificationsService"]
        ?? throw new InvalidOperationException("NotificationsService URL not configured");

    client.BaseAddress = new Uri(notificationsUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent", "Profiles-Service/1.0");
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

// ===========================
// MassTransit + RabbitMQ Configuration
// ===========================
builder.Services.AddMassTransit(x =>
{
    // One queue per service+consumer ("profiles-<Message>"): the default name is the consumer class name, so two services with a same-named consumer would compete for one queue and split the messages.
    x.SetEndpointNameFormatter(new DefaultEndpointNameFormatter("profiles-", includeNamespace: false));

    // Register consumers
    x.AddConsumer<OsitoPolar.Profiles.Service.Application.EventHandlers.UserRegisteredEventConsumer>();
    x.AddConsumer<OsitoPolar.Profiles.Service.Application.EventHandlers.ServicePaymentCompletedEventConsumer>();
    x.AddConsumer<OsitoPolar.Profiles.Service.Application.EventHandlers.EquipmentRentalCompletedEventConsumer>();

    // Configure RabbitMQ
    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitMqHost = builder.Configuration["RabbitMQ:Host"] ?? "localhost";
        var rabbitMqPort = builder.Configuration["RabbitMQ:Port"] ?? "5672";
        var rabbitMqUser = builder.Configuration["RabbitMQ:Username"] ?? "guest";
        var rabbitMqPass = builder.Configuration["RabbitMQ:Password"] is { Length: > 0 } rmqPass ? rmqPass : "guest";

        cfg.Host($"rabbitmq://{rabbitMqHost}:{rabbitMqPort}", h =>
        {
            h.Username(rabbitMqUser);
            h.Password(rabbitMqPass);
        });

        // Configure message retry policy
        cfg.UseMessageRetry(r => r.Incremental(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)));

        // Auto-configure all consumers
        cfg.ConfigureEndpoints(context);
    });
});

Console.WriteLine("✅ MassTransit + RabbitMQ configured for Profiles Service");

// Controllers
builder.Services.AddControllers(options =>
{
    options.Conventions.Add(new KebabCaseRouteNamingConvention());
})
    .AddJsonOptions(o => OsitoPolar.Profiles.Service.Shared.Contracts.ApiJson.Configure(o.JsonSerializerOptions));
OsitoPolar.Profiles.Service.Shared.Contracts.ApiContractExtensions.AddApiContract(builder.Services);

// Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "OsitoPolar Profiles Service API",
        Version = "v1",
        Description = "Profiles Microservice - User Profiles Management"
    });
    options.EnableAnnotations();
});

builder.Services.AddOsitoHealth().AddDbContextReadyCheck<ProfilesDbContext>();

var app = builder.Build();

// Auto-create database and apply migrations on startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<ProfilesDbContext>();
    var logger = services.GetRequiredService<ILogger<Program>>();

    try
    {
        logger.LogInformation("🔍 Checking database connection...");

        // Ensure database is created
        var created = false;
        if (builder.Configuration.GetValue<bool>("Database:UseMigrations")) context.Database.Migrate(); // baseline first, see SCHEMA-CHANGES.md
        else
        {
            created = context.Database.EnsureCreated();
            // Databases created by an older model never get new tables/columns from EnsureCreated: add them (additive, idempotent, never throws).
            if (builder.Configuration.GetValue("Database:AutoUpgrade", true))
                OsitoPolar.Shared.Schema.SchemaUpgrader.UpgradeAsync(context, scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SchemaUpgrader")).GetAwaiter().GetResult();
        }
        if (created)
        {
            logger.LogInformation("✅ Database 'ositopolar_profiles' created successfully");
        }
        else
        {
            logger.LogInformation("✅ Database 'ositopolar_profiles' already exists");
        }

        logger.LogInformation("✅ Database connection successful");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "❌ Failed to create or connect to database");
        logger.LogWarning("⚠️ Service will start anyway, but database operations will fail");
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

OsitoPolar.Profiles.Service.Shared.Contracts.ApiContractExtensions.UseApiExceptionHandler(app);
app.UseCors("AllowAllPolicy");

// JWT Authorization Middleware - validates tokens and sets HttpContext.Items["User"]
app.UseRequestAuthorization();

// Optional Idempotency-Key on POST (after auth so the caller is known)
OsitoPolar.Profiles.Service.Shared.Infrastructure.Idempotency.IdempotencyExtensions.UseIdempotency(app,
    ctx => (ctx.Items["User"] as OsitoPolar.Profiles.Service.Shared.Domain.Model.User)?.Id ?? 0);

app.UseAuthorization();

app.MapControllers();
app.MapOsitoHealth();

Console.WriteLine("🚀 Profiles Service running on port 5002");

app.Run();
