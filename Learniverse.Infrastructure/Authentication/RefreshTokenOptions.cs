namespace Learniverse.Infrastructure.Authentication;

public sealed class RefreshTokenOptions
{
    public const string SectionName = "RefreshToken";

    public int InactivityExpirationDays { get; set; } = 7;

    public int MaximumSessionAgeDays { get; set; } = 30;

    public int CleanupRetentionDays { get; set; } = 30;
}
