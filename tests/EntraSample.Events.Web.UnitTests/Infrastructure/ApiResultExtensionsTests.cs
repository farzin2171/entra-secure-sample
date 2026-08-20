using EntraSample.Events.Client;
using EntraSample.Events.Web.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EntraSample.Events.Web.UnitTests.Infrastructure;

/// <summary>
/// The central ApiResult → IActionResult translation (T137): the validation-errors copy into
/// ModelState is what makes FR-112's field-anchored feedback fall out of the standard tag
/// helpers, and the shared arms must render the shared pages with honest status codes —
/// including the deliberately unreachable forbidden → AccessDenied arm.
/// </summary>
public class ApiResultExtensionsTests
{
    private sealed class TestController : Controller
    {
    }

    private static TestController NewController() =>
        new()
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    /// <summary>Runs the translation with only the shared arms — success is never interesting there.</summary>
    private static IActionResult CallToActionResult(Controller controller, ApiResult result) =>
        result.ToActionResult(controller, () => new OkResult());

    [Fact]
    public void CopyValidationErrorsTo_CopiesEveryFieldAndEveryMessage()
    {
        var result = ApiResult.ValidationFailure(new Dictionary<string, string[]>
        {
            ["Title"] = ["Title is required."],
            ["EndsAt"] = ["End must be after start.", "End must not be in the past."],
        });
        var controller = NewController();

        result.CopyValidationErrorsTo(controller.ModelState);

        controller.ModelState.IsValid.Should().BeFalse();
        controller.ModelState["Title"]!.Errors.Select(error => error.ErrorMessage)
            .Should().Equal("Title is required.");
        controller.ModelState["EndsAt"]!.Errors.Select(error => error.ErrorMessage)
            .Should().Equal("End must be after start.", "End must not be in the past.");
    }

    [Fact]
    public void ToActionResult_Success_ReturnsTheSuccessResult()
    {
        var expected = new OkResult();

        var actual = ApiResult.Success().ToActionResult(NewController(), () => expected);

        actual.Should().BeSameAs(expected);
    }

    [Fact]
    public void ToActionResult_ValidationFailure_FillsModelStateThenRedisplays()
    {
        var result = ApiResult.ValidationFailure(new Dictionary<string, string[]>
        {
            ["Capacity"] = ["Capacity must be at least 1."],
        });
        var controller = NewController();
        var redisplay = new ViewResult();
        var modelStateWasFilledFirst = false;

        var actual = result.ToActionResult(
            controller,
            () => new OkResult(),
            onValidationFailure: () =>
            {
                modelStateWasFilledFirst = !controller.ModelState.IsValid;
                return redisplay;
            });

        actual.Should().BeSameAs(redisplay);
        modelStateWasFilledFirst.Should().BeTrue(
            "the redisplayed form must already see the API's errors in ModelState (FR-112)");
    }

    [Fact]
    public void ToActionResult_NotFound_RendersTheNotFoundPageWithAnHonest404()
    {
        var controller = NewController();

        var actual = CallToActionResult(controller,ApiResult.NotFound());

        actual.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be("NotFound");
        controller.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    [Fact]
    public void ToActionResult_Conflict_HandsTheMessageToTheConflictLanding()
    {
        var controller = NewController();
        string? received = null;

        var actual = ApiResult.Conflict("The program was cancelled meanwhile.").ToActionResult(
            controller,
            () => new OkResult(),
            onConflict: message =>
            {
                received = message;
                return new ViewResult();
            });

        received.Should().Be(
            "The program was cancelled meanwhile.",
            "the coordinator gets the API's plain-language explanation (FR-113)");
    }

    [Fact]
    public void ToActionResult_Forbidden_WithoutOnForbidden_RendersAccessDenied()
    {
        // The existing default is unchanged for call sites that supply no onForbidden.
        var controller = NewController();

        var actual = CallToActionResult(controller,ApiResult.Forbidden());

        actual.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be("AccessDenied");
        controller.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public void ToActionResult_Forbidden_WithOnForbidden_InvokesItAndSetsA403()
    {
        // FR-317, contracts/forbidden-handling.md: a supplied onForbidden runs instead of the
        // generic AccessDenied page, so the caller can redisplay its own page with a message and
        // the submitted input intact.
        var controller = NewController();
        var expected = new ViewResult();
        var invoked = false;

        var actual = ApiResult.Forbidden().ToActionResult(
            controller,
            () => new OkResult(),
            onForbidden: () =>
            {
                invoked = true;
                return expected;
            });

        invoked.Should().BeTrue("the supplied onForbidden must run instead of the generic default");
        actual.Should().BeSameAs(expected);
        controller.Response.StatusCode.Should().Be(
            StatusCodes.Status403Forbidden, "the status is set honestly regardless of which view renders");
    }

    [Fact]
    public void ToActionResult_Unavailable_RendersServiceUnavailable()
    {
        var controller = NewController();

        var actual = CallToActionResult(controller,ApiResult.Unavailable());

        actual.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be("ServiceUnavailable");
        controller.Response.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
    }

    [Fact]
    public void ToActionResult_UnhandledOutcome_DegradesToServiceUnavailable()
    {
        // A flow that supplied no conflict handler still renders a page, never leaks (FR-116).
        var controller = NewController();

        var actual = CallToActionResult(controller,ApiResult.Conflict("unexpected here"));

        actual.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be("ServiceUnavailable");
    }
}
