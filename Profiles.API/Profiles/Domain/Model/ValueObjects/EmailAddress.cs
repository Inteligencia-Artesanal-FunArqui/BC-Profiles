namespace OsitoPolar.Profiles.Service.Domain.Model.ValueObjects;

public record EmailAddress(string Address)
{
    public EmailAddress() : this(string.Empty) {}
}