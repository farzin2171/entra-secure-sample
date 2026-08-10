using Microsoft.Playwright;

namespace EntraSample.Events.Web.UiTests.Infrastructure;

/// <summary>
/// The coordinator's moves, expressed once: create, open, publish, cancel — everything through
/// the real pages, never the API directly, so every helper is itself exercising the flows
/// under test. Titles carry a unique suffix so tests never see each other's data.
/// </summary>
public static class UiFlows
{
    /// <summary>A future start date every valid form uses (creation rejects the past).</summary>
    public const string ValidStartsAt = "2027-05-01T09:00";

    /// <summary>A future end date after <see cref="ValidStartsAt"/>.</summary>
    public const string ValidEndsAt = "2027-05-02T17:00";

    /// <summary>A collision-proof title: tests share one API instance.</summary>
    public static string UniqueTitle(string prefix) => $"{prefix}-{Guid.NewGuid().ToString("N")[..8]}";

    /// <summary>Creates a program through the create form; lands on the catalogue.</summary>
    public static async Task CreateProgramAsync(
        IPage page,
        string title,
        string location = "Montreal",
        string capacity = "100")
    {
        await page.GotoAsync("/event-programs/create");
        await page.FillAsync("#Title", title);
        await page.FillAsync("#Location", location);
        await page.FillAsync("#Capacity", capacity);
        await page.FillAsync("#StartsAt", ValidStartsAt);
        await page.FillAsync("#EndsAt", ValidEndsAt);
        await page.ClickAsync("form button[type=submit]");
        await page.WaitForLoadStateAsync();
    }

    /// <summary>Finds the program in the catalogue by search and opens its details page.</summary>
    public static async Task OpenDetailsAsync(IPage page, string title)
    {
        await page.GotoAsync($"/?search={Uri.EscapeDataString(title)}");
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = title, Exact = true })
            .ClickAsync();
        await page.WaitForLoadStateAsync();
    }

    /// <summary>Publishes from the details page; lands back on details.</summary>
    public static async Task PublishFromDetailsAsync(IPage page)
    {
        await page.ClickAsync("#action-publish button");
        await page.WaitForLoadStateAsync();
    }

    /// <summary>Cancels from the details page, through the confirmation page; lands on details.</summary>
    public static async Task CancelFromDetailsAsync(IPage page)
    {
        await page.ClickAsync("#action-cancel");
        await page.WaitForLoadStateAsync();
        await page.ClickAsync("form button[type=submit]");
        await page.WaitForLoadStateAsync();
    }

    /// <summary>Creates a program and drives it to the requested status, ending on its details page.</summary>
    public static async Task CreateWithStatusAsync(IPage page, string title, string status)
    {
        await CreateProgramAsync(page, title);
        await OpenDetailsAsync(page, title);

        if (status is "published" or "cancelled")
        {
            await PublishFromDetailsAsync(page);
        }

        if (status is "cancelled")
        {
            await CancelFromDetailsAsync(page);
        }
    }

    /// <summary>The page's visible text — entities decoded, markup stripped.</summary>
    public static Task<string> BodyTextAsync(IPage page) => page.InnerTextAsync("body");
}
