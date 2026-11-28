using Microsoft.EntityFrameworkCore;
using EntityFrameworkCore.CreatedUpdatedDate.Extensions;
using OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Idempotency;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Inbox;

namespace OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Configuration;

/// <summary>
/// Profiles Bounded Context database context
/// </summary>
public class ProfilesDbContext(DbContextOptions<ProfilesDbContext> options) : DbContext(options)
{
    protected override void OnConfiguring(DbContextOptionsBuilder builder)
    {
        // Add the created and updated interceptor
        builder.AddCreatedUpdatedInterceptor();
        base.OnConfiguring(builder);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Apply Profiles context configuration
        builder.ApplyProfilesConfiguration();
        builder.ApplyInboxConfiguration();
        builder.ApplyIdempotencyConfiguration();

        // Apply snake_case naming convention
        builder.UseSnakeCaseNamingConvention();
    }
}
