using System.Security.Claims;
using EntraSample.Events.Api.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using NSubstitute;

namespace EntraSample.Events.UnitTests.Security;

/// <summary>
/// User Stories 1 and 4: verifies <see cref="EntraAuthorizationContext"/> maps the four
/// independent Entra ID permissions onto the Phase 1 three-flag seam exactly per data-model.md /
/// research.md R3 — <c>CanEdit</c> is the only flag with an OR (Write or Cancel); the other two
/// map one-to-one — and resolves <c>CurrentUserId</c> per the <c>oid</c> → <c>azp</c> →
/// <c>appid</c> precedence (research.md R3, spec FR-007).
/// </summary>
public class EntraAuthorizationContextTests
{
    private static EntraAuthorizationContext CreateContextWithClaims(params Claim[] claims)
    {
        var identity = new ClaimsIdentity(claims, "Test");
        var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        return new EntraAuthorizationContext(accessor);
    }

    private static EntraAuthorizationContext CreateContext(params string[] roles) =>
        CreateContextWithClaims(roles.Select(role => new Claim("roles", role)).ToArray());

    [Fact]
    public void CanEdit_WhenWriteIsGranted_IsTrue()
    {
        CreateContext("EventPrograms.Write").CanEdit.Should().BeTrue();
    }

    [Fact]
    public void CanEdit_WhenCancelIsGranted_IsTrue()
    {
        CreateContext("EventPrograms.Cancel").CanEdit.Should().BeTrue();
    }

    [Fact]
    public void CanEdit_WhenNeitherWriteNorCancelIsGranted_IsFalse()
    {
        CreateContext("EventPrograms.Read", "EventPrograms.Publish").CanEdit.Should().BeFalse();
    }

    [Fact]
    public void CanPublish_WhenPublishIsGranted_IsTrue()
    {
        CreateContext("EventPrograms.Publish").CanPublish.Should().BeTrue();
    }

    [Fact]
    public void CanPublish_WhenOnlyOtherPermissionsAreGranted_IsFalse()
    {
        CreateContext("EventPrograms.Read", "EventPrograms.Write", "EventPrograms.Cancel").CanPublish.Should().BeFalse();
    }

    [Fact]
    public void CanDelete_WhenWriteIsGranted_IsTrue()
    {
        CreateContext("EventPrograms.Write").CanDelete.Should().BeTrue();
    }

    [Fact]
    public void CanDelete_WhenOnlyOtherPermissionsAreGranted_IsFalse()
    {
        CreateContext("EventPrograms.Read", "EventPrograms.Publish", "EventPrograms.Cancel").CanDelete.Should().BeFalse();
    }

    [Fact]
    public void CurrentUserId_WhenOidIsPresent_ResolvesOidRegardlessOfOtherClaims()
    {
        var context = CreateContextWithClaims(
            new Claim("oid", "user-object-id"),
            new Claim("azp", "app-client-id"),
            new Claim("appid", "v1-app-id"));

        context.CurrentUserId.Should().Be("user-object-id");
    }

    [Fact]
    public void CurrentUserId_WhenOidIsAbsent_ResolvesAzp()
    {
        var context = CreateContextWithClaims(
            new Claim("azp", "app-client-id"),
            new Claim("appid", "v1-app-id"));

        context.CurrentUserId.Should().Be("app-client-id");
    }

    [Fact]
    public void CurrentUserId_WhenOnlyAppidIsPresent_ResolvesAppid()
    {
        var context = CreateContextWithClaims(new Claim("appid", "v1-app-id"));

        context.CurrentUserId.Should().Be("v1-app-id");
    }

    [Fact]
    public void CurrentUserId_WhenNoIdentifyingClaimIsPresent_IsNull()
    {
        var context = CreateContextWithClaims(new Claim("roles", "EventPrograms.Read"));

        context.CurrentUserId.Should().BeNull();
    }
}
