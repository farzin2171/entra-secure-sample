using EntraSample.Events.Web.UiTests.Infrastructure;
using FluentAssertions;

namespace EntraSample.Events.Web.UiTests;

/// <summary>
/// The spec's edge cases at browser level: a stopped API becomes the service-unavailable page
/// with a retry link and no exception detail (FR-115, FR-116), a stale identifier becomes the
/// not-found page with a way back, a page past the last stays usable, and a cancelled program
/// hides edit and publish rather than offering them and failing.
/// </summary>
[Collection(SampleAppsCollection.Name)]
public class EdgeCases
{
    private readonly SampleAppsFixture _apps;

    public EdgeCases(SampleAppsFixture apps)
    {
        _apps = apps;
    }

    [Fact]
    public async Task ApiStopped_CatalogueBecomesServiceUnavailableWithARetryLink()
    {
        var page = await _apps.NewPageAsync();
        _apps.StopApi();
        try
        {
            await page.GotoAsync("/");
            var body = await UiFlows.BodyTextAsync(page);

            body.Should().Contain("not responding", "the coordinator gets an explanation (FR-115)");
            body.Should().Contain("Try again", "with a retry link");
            body.Should().NotContain("Exception", "never a stack trace (FR-116)");
            body.Should().NotContain("HttpRequestException");
        }
        finally
        {
            // The suite shares one API; put it back (its in-memory data resets — every test
            // creates its own programs, so nothing depends on what was lost).
            await _apps.StartApiAsync();
        }
    }

    [Fact]
    public async Task StaleIdentifier_BecomesNotFoundWithAWayBack()
    {
        var page = await _apps.NewPageAsync();

        await page.GotoAsync($"/event-programs/{Guid.NewGuid()}");
        var body = await UiFlows.BodyTextAsync(page);

        body.Should().Contain("could not be found");
        body.Should().Contain("Back to the catalogue", "the dead end offers a way back (FR-115)");
    }

    [Fact]
    public async Task PageBeyondTheLast_ShowsAnEmptyStateWithUsablePaging()
    {
        var page = await _apps.NewPageAsync();
        var title = UiFlows.UniqueTitle("Beyond");
        await UiFlows.CreateProgramAsync(page, title);

        await page.GotoAsync($"/?search={title}&page=99");
        var body = await UiFlows.BodyTextAsync(page);

        body.Should().Contain("no programs on this page", "past the end is an empty state, not an error");
        body.Should().Contain("Previous", "the paging controls remain usable");
    }

    [Fact]
    public async Task CancelledProgram_HidesEditAndPublishEverywhere()
    {
        var page = await _apps.NewPageAsync();
        var title = UiFlows.UniqueTitle("Gone");
        await UiFlows.CreateWithStatusAsync(page, title, "cancelled");

        (await page.Locator("#action-edit").CountAsync()).Should().Be(0, "absent, not present-but-failing");
        (await page.Locator("#action-publish").CountAsync()).Should().Be(0);
        (await page.Locator("#action-delete").CountAsync()).Should().Be(1, "delete remains legal");

        // Even the edit address itself yields no form, only the details page with a warning.
        var detailsUrl = page.Url;
        await page.GotoAsync(detailsUrl + "/edit");
        (await UiFlows.BodyTextAsync(page)).Should().Contain("A cancelled program cannot be edited.");
        (await page.Locator("#Title").CountAsync()).Should().Be(0, "no editable field is offered");
    }
}
