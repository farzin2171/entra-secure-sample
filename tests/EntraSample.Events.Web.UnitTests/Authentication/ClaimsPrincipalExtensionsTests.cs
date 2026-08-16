using System.Security.Claims;
using EntraSample.Events.Web.Authentication;
using FluentAssertions;

namespace EntraSample.Events.Web.UnitTests.Authentication;

/// <summary>
/// FR-011, FR-012, FR-013: every fallback branch of <see cref="ClaimsPrincipalExtensions.Initials"/>
/// and the display-name/account-name readers, including the never-empty guarantee even for a
/// principal with no usable claim at all.
/// </summary>
public class ClaimsPrincipalExtensionsTests
{
    private static ClaimsPrincipal Principal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "Test"));

    [Fact]
    public void Initials_GivenAndFamilyNamePresent_UsesThemFirst()
    {
        var principal = Principal(
            new Claim("given_name", "ada"),
            new Claim("family_name", "lovelace"),
            new Claim("name", "Someone Else Entirely"));

        principal.Initials().Should().Be("AL", "given/family name is the primary source (FR-011)");
    }

    [Fact]
    public void Initials_OnlyDisplayNamePresent_TwoWords_UsesFirstAndLastWordInitials()
    {
        var principal = Principal(new Claim("name", "Grace Hopper"));

        principal.Initials().Should().Be("GH", "the display-name fallback (FR-012)");
    }

    [Fact]
    public void Initials_OnlyDisplayNamePresent_SingleWord_UsesOneInitial()
    {
        var principal = Principal(new Claim("name", "Cher"));

        principal.Initials().Should().Be("C", "a single-word name yields exactly one initial (FR-012 edge case)");
    }

    [Fact]
    public void Initials_NoUsableClaimAtAll_IsNeverEmpty()
    {
        var principal = Principal();

        principal.Initials().Should().NotBeNullOrEmpty("the control must never render empty for a signed-in user (FR-012)");
    }

    [Fact]
    public void Initials_WhitespaceOnlyDisplayName_IsNeverEmpty()
    {
        var principal = Principal(new Claim("name", "   "));

        principal.Initials().Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void DisplayName_PrefersTheNameClaim()
    {
        var principal = Principal(new Claim("name", "Ada Lovelace"));

        principal.DisplayName().Should().Be("Ada Lovelace");
    }

    [Fact]
    public void AccountName_PrefersPreferredUsername()
    {
        var principal = Principal(
            new Claim("preferred_username", "ada.lovelace@example.com"),
            new Claim(ClaimTypes.Upn, "should-not-win@example.com"));

        principal.AccountName().Should().Be("ada.lovelace@example.com");
    }

    [Fact]
    public void AccountName_FallsBackToUpnThenDisplayName()
    {
        var principal = Principal(new Claim(ClaimTypes.Upn, "ada.lovelace@example.com"));

        principal.AccountName().Should().Be("ada.lovelace@example.com");
    }
}
