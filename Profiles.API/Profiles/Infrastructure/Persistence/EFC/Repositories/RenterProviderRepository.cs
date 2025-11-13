using Microsoft.EntityFrameworkCore;
using OsitoPolar.Profiles.Service.Domain.Model.Aggregates;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Persistence.EFC.Repositories;

namespace OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Repositories;

/// <summary>
/// RenterProvider repository implementation
/// </summary>
public class RenterProviderRepository(ProfilesDbContext context) : BaseRepository<RenterProvider>(context), IRenterProviderRepository
{
    public async Task<RenterProvider?> FindByUserIdAsync(int userId)
    {
        return await Context.Set<RenterProvider>().FirstOrDefaultAsync(rp => rp.UserId == userId);
    }

    public async Task<RenterProvider?> FindByEmailAsync(string email)
    {
        return await Context.Set<RenterProvider>().FirstOrDefaultAsync(rp => rp.EmailAddress == email);
    }

    public async Task<RenterProvider?> FindByCompanyNameAsync(string companyName)
    {
        return await Context.Set<RenterProvider>().FirstOrDefaultAsync(rp => rp.CompanyName == companyName);
    }

    public async Task<bool> ExistsByUserIdAsync(int userId)
    {
        return await Context.Set<RenterProvider>().AnyAsync(rp => rp.UserId == userId);
    }
}
