using Microsoft.EntityFrameworkCore;
using OsitoPolar.Profiles.Service.Domain.Model.Aggregates;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Persistence.EFC.Repositories;

namespace OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Repositories;

/// <summary>
/// Owner repository implementation
/// </summary>
public class OwnerRepository(ProfilesDbContext context) : BaseRepository<Owner>(context), IOwnerRepository
{
    public async Task<Owner?> FindByUserIdAsync(int userId)
    {
        return await Context.Set<Owner>().FirstOrDefaultAsync(o => o.UserId == userId);
    }

    public async Task<Owner?> FindByEmailAsync(string email)
    {
        return await Context.Set<Owner>().FirstOrDefaultAsync(o => o.EmailAddress == email);
    }

    public async Task<bool> ExistsByUserIdAsync(int userId)
    {
        return await Context.Set<Owner>().AnyAsync(o => o.UserId == userId);
    }
}
