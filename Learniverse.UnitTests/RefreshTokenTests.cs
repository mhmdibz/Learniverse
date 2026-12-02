using Learniverse.Domain.Entities;
using Learniverse.Domain.Exceptions;

namespace Learniverse.UnitTests;

public sealed class RefreshTokenTests
{
    private static readonly DateTime CreatedAtUtc =
        new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_WithValidValues_TrimsUserIdAndStoresValues()
    {
        var familyId = Guid.NewGuid();
        var expiresAtUtc = CreatedAtUtc.AddDays(7);
        var absoluteExpiresAtUtc = CreatedAtUtc.AddDays(30);

        var token = RefreshToken.Create(
            " user-123 ", "token-hash", familyId,
            CreatedAtUtc, expiresAtUtc, absoluteExpiresAtUtc);

        Assert.Equal("user-123", token.UserId);
        Assert.Equal("token-hash", token.TokenHash);
        Assert.Equal(familyId, token.FamilyId);
        Assert.Equal(CreatedAtUtc, token.CreatedAtUtc);
        Assert.Equal(expiresAtUtc, token.ExpiresAtUtc);
        Assert.Equal(absoluteExpiresAtUtc, token.AbsoluteExpiresAtUtc);
        Assert.Null(token.RevokedAtUtc);
        Assert.Null(token.ReplacedByTokenHash);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithMissingUserId_ThrowsDomainException(string? userId)
    {
        Assert.Throws<DomainException>(() => RefreshToken.Create(
            userId!, "token-hash", Guid.NewGuid(), CreatedAtUtc,
            CreatedAtUtc.AddDays(7), CreatedAtUtc.AddDays(30)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithMissingTokenHash_ThrowsDomainException(string? tokenHash)
    {
        Assert.Throws<DomainException>(() => RefreshToken.Create(
            "user-123", tokenHash!, Guid.NewGuid(), CreatedAtUtc,
            CreatedAtUtc.AddDays(7), CreatedAtUtc.AddDays(30)));
    }

    [Fact]
    public void Create_WithEmptyFamilyId_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => RefreshToken.Create(
            "user-123", "token-hash", Guid.Empty, CreatedAtUtc,
            CreatedAtUtc.AddDays(7), CreatedAtUtc.AddDays(30)));
    }

    [Fact]
    public void Create_WhenExpiryIsNotAfterCreation_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => RefreshToken.Create(
            "user-123", "token-hash", Guid.NewGuid(), CreatedAtUtc,
            CreatedAtUtc, CreatedAtUtc.AddDays(30)));
    }

    [Fact]
    public void Create_WhenExpiryExceedsAbsoluteExpiry_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => RefreshToken.Create(
            "user-123", "token-hash", Guid.NewGuid(), CreatedAtUtc,
            CreatedAtUtc.AddDays(30), CreatedAtUtc.AddDays(7)));
    }

    [Fact]
    public void IsUsableAt_BeforeExpirationsAndBeforeRevocation_ReturnsTrue()
    {
        var token = CreateToken();

        Assert.True(token.IsUsableAt(CreatedAtUtc.AddDays(1)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IsUsableAt_AtOrAfterExpiry_ReturnsFalse(bool oneTickAfter)
    {
        var token = CreateToken();
        var now = oneTickAfter
            ? token.ExpiresAtUtc.AddTicks(1)
            : token.ExpiresAtUtc;

        Assert.False(token.IsUsableAt(now));
    }

    [Fact]
    public void IsUsableAt_AtAbsoluteExpiry_ReturnsFalse()
    {
        var expiry = CreatedAtUtc.AddDays(30);
        var token = CreateToken(expiry, expiry);

        Assert.False(token.IsUsableAt(expiry));
    }

    [Fact]
    public void IsUsableAt_AfterRevocation_ReturnsFalse()
    {
        var token = CreateToken();
        token.Revoke(CreatedAtUtc.AddHours(1));

        Assert.False(token.IsUsableAt(CreatedAtUtc.AddHours(2)));
    }

    [Fact]
    public void Revoke_WhenCalledAgain_PreservesFirstRevocationData()
    {
        var token = CreateToken();
        var firstRevocation = CreatedAtUtc.AddHours(1);
        token.Revoke(firstRevocation, "replacement-1");

        token.Revoke(CreatedAtUtc.AddHours(2), "replacement-2");

        Assert.Equal(firstRevocation, token.RevokedAtUtc);
        Assert.Equal("replacement-1", token.ReplacedByTokenHash);
    }

    private static RefreshToken CreateToken(
        DateTime? expiresAtUtc = null,
        DateTime? absoluteExpiresAtUtc = null)
    {
        return RefreshToken.Create(
            "user-123", "token-hash", Guid.NewGuid(), CreatedAtUtc,
            expiresAtUtc ?? CreatedAtUtc.AddDays(7),
            absoluteExpiresAtUtc ?? CreatedAtUtc.AddDays(30));
    }
}
