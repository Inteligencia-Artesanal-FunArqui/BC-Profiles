using OsitoPolar.Profiles.Service.Domain.Model.Aggregates;
using OsitoPolar.Profiles.Service.Domain.Model.ValueObjects;
using OsitoPolar.Profiles.Service.Domain.Repositories;
using OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.Profiles.Service.Shared.Infrastructure.Persistence.EFC.Repositories;

namespace OsitoPolar.Profiles.Service.Infrastructure.Persistence.EFC.Repositories;

public class ProfileRepository(ProfilesDbContext context)
: BaseRepository<Profile>(context), IProfileRepository
{
 public Task<Profile?> FindProfileByEmailAsync(EmailAddress email)
 {
  return Task.FromResult(Context.Set<Profile>().FirstOrDefault(p => p.Email == email));
 }    
}