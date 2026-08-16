using System.Security.Claims;
using EntraSample.Events.Web.Authentication;
using EntraSample.Events.Web.Security;
using EntraSample.Events.Web.UnitTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace EntraSample.Events.Web.UnitTests.Security;

/// <summary>
/// data-model.md's mapping — API access token <c>roles</c> → <see cref="IUserPermissions"/> —
/// mirroring the Services-layer <c>EntraAuthorizationContext</c> tests (research.md R1):
/// <see cref="ClaimsUserPermissions.CanEdit"/> is the only flag with an OR (Write or Cancel); the
/// other two map one-to-one. Includes the case where the signed-in user's token carries no
/// <c>roles</c> claim at all, and the anonymous case, where no token is ever acquired.
/// </summary>
public class ClaimsUserPermissionsTests
{
    private static readonly IOptions<EventProgramsApiOptions> ApiOptions =
        Options.Create(new EventProgramsApiOptions { Scopes = ["api://test-api/.default"], AppOnlyScope = "api://test-api/.default" });

    private static ClaimsUserPermissions CreateSignedIn(params string[] roles)
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", "Ada Lovelace")], "Test")),
        };
        var accessor = new StaticHttpContextAccessor(httpContext);
        var tokenAcquisition = new StubTokenAcquisition
        {
            UserAccessToken = _ => StubTokenAcquisition.BuildAccessToken(roles),
        };

        return new ClaimsUserPermissions(accessor, tokenAcquisition, ApiOptions);
    }

    private static ClaimsUserPermissions CreateAnonymous()
    {
        var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) };
        var accessor = new StaticHttpContextAccessor(httpContext);
        var tokenAcquisition = new StubTokenAcquisition
        {
            UserAccessToken = _ => throw new InvalidOperationException(
                "Must not be called for an anonymous user."),
        };

        return new ClaimsUserPermissions(accessor, tokenAcquisition, ApiOptions);
    }

    private sealed class StaticHttpContextAccessor : IHttpContextAccessor
    {
        public StaticHttpContextAccessor(HttpContext httpContext)
        {
            HttpContext = httpContext;
        }

        public HttpContext? HttpContext { get; set; }
    }

    [Fact]
    public void CanEdit_WhenWriteIsGranted_IsTrue()
    {
        CreateSignedIn("EventPrograms.Write").CanEdit.Should().BeTrue();
    }

    [Fact]
    public void CanEdit_WhenCancelIsGranted_IsTrue()
    {
        CreateSignedIn("EventPrograms.Cancel").CanEdit.Should().BeTrue();
    }

    [Fact]
    public void CanEdit_WhenNeitherWriteNorCancelIsGranted_IsFalse()
    {
        CreateSignedIn("EventPrograms.Read", "EventPrograms.Publish").CanEdit.Should().BeFalse();
    }

    [Fact]
    public void CanPublish_WhenPublishIsGranted_IsTrue()
    {
        CreateSignedIn("EventPrograms.Publish").CanPublish.Should().BeTrue();
    }

    [Fact]
    public void CanPublish_WhenOnlyOtherPermissionsAreGranted_IsFalse()
    {
        CreateSignedIn("EventPrograms.Read", "EventPrograms.Write", "EventPrograms.Cancel")
            .CanPublish.Should().BeFalse();
    }

    [Fact]
    public void CanDelete_WhenWriteIsGranted_IsTrue()
    {
        CreateSignedIn("EventPrograms.Write").CanDelete.Should().BeTrue();
    }

    [Fact]
    public void CanDelete_WhenOnlyOtherPermissionsAreGranted_IsFalse()
    {
        CreateSignedIn("EventPrograms.Read", "EventPrograms.Publish", "EventPrograms.Cancel")
            .CanDelete.Should().BeFalse();
    }

    [Fact]
    public void EveryFlag_WhenTheRolesClaimIsAbsentEntirely_IsFalse()
    {
        var permissions = CreateSignedIn();

        permissions.CanEdit.Should().BeFalse();
        permissions.CanPublish.Should().BeFalse();
        permissions.CanDelete.Should().BeFalse();
    }

    [Fact]
    public void EveryFlag_WhenAnonymous_IsFalse_AndNoTokenIsEverAcquired()
    {
        // Anonymous visitors must never trigger a delegated token acquisition attempt — there is
        // no signed-in user for MSAL to acquire one for.
        var permissions = CreateAnonymous();

        permissions.CanEdit.Should().BeFalse();
        permissions.CanPublish.Should().BeFalse();
        permissions.CanDelete.Should().BeFalse();
    }

    [Fact]
    public void DisplayName_SignedIn_ReadsTheDisplayNameClaim()
    {
        CreateSignedIn("EventPrograms.Read").DisplayName.Should().Be("Ada Lovelace");
    }

    [Fact]
    public void DisplayName_Anonymous_IsGuest()
    {
        CreateAnonymous().DisplayName.Should().Be("Guest");
    }
}
