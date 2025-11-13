using OsitoPolar.Profiles.Service.Domain.Model.ValueObjects;

namespace OsitoPolar.Profiles.Service.Domain.Model.Queries;

public record GetProfileByEmailQuery(EmailAddress Email);