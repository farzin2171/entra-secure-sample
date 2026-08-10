using EntraSample.Events.Web.UiTests.Infrastructure;
using FluentAssertions;
using Microsoft.Playwright;

namespace EntraSample.Events.Web.UiTests;

/// <summary>
/// The twelve acceptance scenarios (quickstart.md's five-minute tour), one test each, in a real
/// browser against the real API and Web processes — plus US5-3 (delete), which the tour folds
/// into passing mention. The core flows (create, validation, edit, publish, cancel, delete,
/// conflict) run with JavaScript disabled: every state change must be a plain form POST
/// (FR-121). Each test creates its own uniquely-titled data through the UI, so the suite does
/// not depend on the seed or on test ordering.
/// </summary>
[Collection(SampleAppsCollection.Name)]
public class AcceptanceScenarios
{
    private readonly SampleAppsFixture _apps;

    public AcceptanceScenarios(SampleAppsFixture apps)
    {
        _apps = apps;
    }

    [Fact]
    public async Task Scenario01_Catalogue_ListsProgramsWithDetailsAndStatusBadge()
    {
        var page = await _apps.NewPageAsync();
        var title = UiFlows.UniqueTitle("Cat");
        await UiFlows.CreateProgramAsync(page, title, location: "Halifax", capacity: "123");

        await page.GotoAsync($"/?search={title}");
        var body = await UiFlows.BodyTextAsync(page);

        body.Should().Contain(title);
        body.Should().Contain("Halifax");
        body.Should().Contain("123");
        body.Should().Contain("2027-05-01 09:00", "the start date is listed");
        body.Should().Contain("2027-05-02 17:00", "the end date is listed");
        (await page.Locator(".badge", new PageLocatorOptions { HasText = "Draft" }).CountAsync())
            .Should().BeGreaterThan(0, "the status travels as a badge (FR-101)");
    }

    [Fact]
    public async Task Scenario02_Paging_MovesBetweenPagesWithPositionShown()
    {
        var page = await _apps.NewPageAsync();
        var prefix = UiFlows.UniqueTitle("Page");
        await UiFlows.CreateProgramAsync(page, $"{prefix} Alpha");
        await UiFlows.CreateProgramAsync(page, $"{prefix} Beta");

        // pageSize honoured from the address (research R11) makes two pages out of two programs.
        await page.GotoAsync($"/?search={Uri.EscapeDataString(prefix)}&pageSize=1");
        (await UiFlows.BodyTextAsync(page)).Should().Contain("Page 1 of 2", "the position is indicated (FR-102)");

        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Next" }).ClickAsync();
        await page.WaitForLoadStateAsync();

        page.Url.Should().Contain("page=2", "the position lives in the address (FR-105)");
        (await UiFlows.BodyTextAsync(page)).Should().Contain("Page 2 of 2");
    }

    [Fact]
    public async Task Scenario03_Filter_ShowsOnlyThatStatusAndStaysVisiblyApplied()
    {
        var page = await _apps.NewPageAsync();
        var prefix = UiFlows.UniqueTitle("Flt");
        await UiFlows.CreateProgramAsync(page, $"{prefix} StaysDraft");
        await UiFlows.CreateWithStatusAsync(page, $"{prefix} GetsPublished", "published");

        await page.GotoAsync($"/?status=draft&search={Uri.EscapeDataString(prefix)}");
        var body = await UiFlows.BodyTextAsync(page);

        body.Should().Contain($"{prefix} StaysDraft");
        body.Should().NotContain($"{prefix} GetsPublished", "only the filtered status is listed (FR-103)");
        (await page.InputValueAsync("#status")).Should().Be("draft", "the filter remains visible as applied");
    }

    [Fact]
    public async Task Scenario04_Search_MatchesTitleOrLocationOnly()
    {
        var page = await _apps.NewPageAsync();
        var title = UiFlows.UniqueTitle("Src");
        var location = $"Ville-{Guid.NewGuid().ToString("N")[..8]}";
        await UiFlows.CreateProgramAsync(page, title, location: location);

        await page.GotoAsync($"/?search={location}");
        (await UiFlows.BodyTextAsync(page)).Should().Contain(title, "search matches on location (FR-104)");

        await page.GotoAsync($"/?search=no-such-term-{Guid.NewGuid():N}");
        (await UiFlows.BodyTextAsync(page)).Should().Contain("Nothing matched");
    }

    [Fact]
    public async Task Scenario05_CopiedAddress_ReproducesTheViewElsewhere()
    {
        var page = await _apps.NewPageAsync();
        var prefix = UiFlows.UniqueTitle("Shr");
        await UiFlows.CreateProgramAsync(page, $"{prefix} Alpha");
        await UiFlows.CreateProgramAsync(page, $"{prefix} Beta");

        var address = $"/?status=draft&search={Uri.EscapeDataString(prefix)}&pageSize=1&page=2";
        await page.GotoAsync(address);
        var original = await UiFlows.BodyTextAsync(page);

        // A second browser context is a private window: no shared cookies, only the address.
        var elsewhere = await _apps.NewPageAsync();
        await elsewhere.GotoAsync(address);
        var reproduced = await UiFlows.BodyTextAsync(elsewhere);

        original.Should().Contain("Page 2 of 2");
        reproduced.Should().Contain("Page 2 of 2", "the address alone reproduces the view (FR-105)");
        reproduced.Should().Contain(prefix);
        (await elsewhere.InputValueAsync("#status")).Should().Be("draft");
    }

    [Fact]
    public async Task Scenario06_Details_ShowFullDetailsAndOnlyTheLegalActions()
    {
        var page = await _apps.NewPageAsync();
        var title = UiFlows.UniqueTitle("Dtl");
        await UiFlows.CreateProgramAsync(page, title, location: "Ottawa", capacity: "77");
        await UiFlows.OpenDetailsAsync(page, title);

        var body = await UiFlows.BodyTextAsync(page);
        body.Should().Contain(title).And.Contain("Ottawa").And.Contain("77");

        (await page.Locator("#action-edit").CountAsync()).Should().Be(1, "a draft can be edited");
        (await page.Locator("#action-publish").CountAsync()).Should().Be(1, "a draft can be published");
        (await page.Locator("#action-delete").CountAsync()).Should().Be(1, "any program can be deleted");
        (await page.Locator("#action-cancel").CountAsync()).Should().Be(0, "a draft cannot be cancelled (FR-109)");
    }

    [Fact]
    public async Task Scenario07_Create_ValidDetails_LandsOnCatalogueWithNamedConfirmation()
    {
        // Core flow → JavaScript disabled (FR-121).
        var page = await _apps.NewPageAsync(javaScriptEnabled: false);
        var title = UiFlows.UniqueTitle("New");

        await UiFlows.CreateProgramAsync(page, title);

        new Uri(page.Url).AbsolutePath.Should().BeOneOf(
            new[] { "/", "/event-programs" }, "success returns to the catalogue (FR-107)");
        (await UiFlows.BodyTextAsync(page)).Should().Contain(
            $"Program \"{title}\" was created.", "the confirmation names the program (FR-114)");
    }

    [Fact]
    public async Task Scenario08_Create_EndBeforeStart_RedisplaysWithMessageOnTheDateFields()
    {
        var page = await _apps.NewPageAsync(javaScriptEnabled: false);
        var title = UiFlows.UniqueTitle("Bad");

        await page.GotoAsync("/event-programs/create");
        await page.FillAsync("#Title", title);
        await page.FillAsync("#Location", "Montreal");
        await page.FillAsync("#Capacity", "100");
        await page.FillAsync("#StartsAt", "2027-05-02T09:00");
        await page.FillAsync("#EndsAt", "2027-05-01T09:00");
        await page.ClickAsync("form button[type=submit]");
        await page.WaitForLoadStateAsync();

        // The rejection came from the API (scripts are off) and sits on the date fields (FR-112).
        (await page.InnerTextAsync("span[data-valmsg-for='EndsAt']")).Should().NotBeNullOrWhiteSpace();
        (await page.InputValueAsync("#Title")).Should().Be(title, "input is preserved (FR-111)");
        (await page.InputValueAsync("#StartsAt")).Should().Contain("2027-05-02T09:00");
    }

    [Fact]
    public async Task Scenario09_Edit_Draft_ChangeAppearsInCatalogueWithConfirmation()
    {
        var page = await _apps.NewPageAsync(javaScriptEnabled: false);
        var title = UiFlows.UniqueTitle("Edt");
        await UiFlows.CreateProgramAsync(page, title);
        await UiFlows.OpenDetailsAsync(page, title);

        await page.ClickAsync("#action-edit");
        await page.WaitForLoadStateAsync();
        await page.FillAsync("#Location", "Quebec City");
        await page.ClickAsync("form button[type=submit]");
        await page.WaitForLoadStateAsync();

        (await UiFlows.BodyTextAsync(page)).Should().Contain(
            $"Program \"{title}\" was updated.", "the change is confirmed (US4-1)");
        await page.GotoAsync($"/?search={title}");
        (await UiFlows.BodyTextAsync(page)).Should().Contain(
            "Quebec City", "the catalogue reflects the change (FR-108)");
    }

    [Fact]
    public async Task Scenario10_Publish_Draft_BadgeFlipsToPublished()
    {
        var page = await _apps.NewPageAsync(javaScriptEnabled: false);
        var title = UiFlows.UniqueTitle("Pub");
        await UiFlows.CreateProgramAsync(page, title);
        await UiFlows.OpenDetailsAsync(page, title);

        await UiFlows.PublishFromDetailsAsync(page);

        var body = await UiFlows.BodyTextAsync(page);
        body.Should().Contain("The program is now published.");
        (await page.Locator(".badge").InnerTextAsync()).Should().Be(
            "Published", "the badge changed (US5-1)");
    }

    [Fact]
    public async Task Scenario11_Cancel_ConfirmsFirst_ThenBadgeFlipsAndEditDisappears()
    {
        var page = await _apps.NewPageAsync(javaScriptEnabled: false);
        var title = UiFlows.UniqueTitle("Cnl");
        await UiFlows.CreateWithStatusAsync(page, title, "published");

        // The irreversible action gets a dedicated confirmation page first (FR-110, FR-121).
        await page.ClickAsync("#action-cancel");
        await page.WaitForLoadStateAsync();
        (await UiFlows.BodyTextAsync(page)).Should().Contain("This cannot be undone");

        await page.ClickAsync("form button[type=submit]");
        await page.WaitForLoadStateAsync();

        (await page.Locator(".badge").InnerTextAsync()).Should().Be("Cancelled", "US5-2");
        (await page.Locator("#action-edit").CountAsync()).Should().Be(0, "edit is no longer offered");
    }

    [Fact]
    public async Task Scenario12_PublishRacedByACancel_ExplainsInPlainLanguageOnDetails()
    {
        // Tab one holds the details page of a draft, publish still on offer...
        var page = await _apps.NewPageAsync(javaScriptEnabled: false);
        var title = UiFlows.UniqueTitle("Race");
        await UiFlows.CreateProgramAsync(page, title);
        await UiFlows.OpenDetailsAsync(page, title);

        // ...while a second window publishes and cancels it.
        var otherTab = await _apps.NewPageAsync(javaScriptEnabled: false);
        await UiFlows.OpenDetailsAsync(otherTab, title);
        await UiFlows.PublishFromDetailsAsync(otherTab);
        await UiFlows.CancelFromDetailsAsync(otherTab);

        // The stale publish click is refused with the API's explanation, on details (FR-113).
        await UiFlows.PublishFromDetailsAsync(page);

        var body = await UiFlows.BodyTextAsync(page);
        body.Should().Contain(title, "the coordinator is returned to the program's details");
        body.Should().ContainAny(
            new[] { "cancelled", "Cancelled" });
        body.Should().NotContain("Exception", "a refused transition is a message, not an error page");
        (await page.Locator(".alert-warning").CountAsync()).Should().BeGreaterThan(
            0, "the explanation arrives as a plain-language warning (US5-4)");
    }

    [Fact]
    public async Task ScenarioUS5_3_Delete_ConfirmsFirst_ThenDisappearsWithConfirmation()
    {
        var page = await _apps.NewPageAsync(javaScriptEnabled: false);
        var title = UiFlows.UniqueTitle("Del");
        await UiFlows.CreateProgramAsync(page, title);
        await UiFlows.OpenDetailsAsync(page, title);

        await page.ClickAsync("#action-delete");
        await page.WaitForLoadStateAsync();
        (await UiFlows.BodyTextAsync(page)).Should().Contain("This cannot be undone");

        await page.ClickAsync("form button[type=submit]");
        await page.WaitForLoadStateAsync();

        (await UiFlows.BodyTextAsync(page)).Should().Contain(
            "The program was deleted.", "the removal is confirmed (US5-3)");
        await page.GotoAsync($"/?search={title}");
        (await UiFlows.BodyTextAsync(page)).Should().Contain(
            "Nothing matched", "the program is gone from the catalogue");
    }
}
