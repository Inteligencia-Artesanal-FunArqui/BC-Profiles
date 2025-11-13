using OsitoPolar.Profiles.Service.Domain.Model.Aggregates;
using OsitoPolar.Profiles.Service.Domain.Model.ValueObjects;
using OsitoPolar.Profiles.Service.Shared.Domain.Repositories;

namespace OsitoPolar.Profiles.Service.Domain.Repositories;

public interface IProfileRepository : IBaseRepository<Profile>
{
    Task<Profile?> FindProfileByEmailAsync(EmailAddress email);
}
