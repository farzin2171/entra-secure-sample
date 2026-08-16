using Autofac;
using Autofac.Extensions.DependencyInjection;
using EntraSample.Events.Client;
using EntraSample.Events.Web.Authentication;
using EntraSample.Events.Web.Modules;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.UI;

var builder = WebApplication.CreateBuilder(args);

// Autofac is the composition root, matching the API host (Constitution Article V). Web-layer
// services live in WebModule; the typed API client stays in IServiceCollection because that is
// where IHttpClientFactory lives (research R9).
builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
    container.RegisterModule(new WebModule()));

// Fails at startup — naming the missing key — if AzureAd or EventProgramsApi configuration is
// missing or malformed, rather than on the first request (FR-020).
builder.Services.AddOptions<AzureAdOptions>()
    .Bind(builder.Configuration.GetSection(AzureAdOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<EventProgramsApiOptions>()
    .Bind(builder.Configuration.GetSection(EventProgramsApiOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Fails at startup if EventsApi:BaseUrl, EventProgramsApi:Scopes, or EventProgramsApi:AppOnlyScope
// are missing or malformed (FR-118, FR-019).
builder.Services.AddEventProgramApiClient(builder.Configuration);

builder.Services.AddHttpContextAccessor();

var delegatedScopes = builder.Configuration
    .GetSection($"{EventProgramsApiOptions.SectionName}:Scopes").Get<string[]>() ?? [];

// AuthorizeForScopesAttribute's ScopeKeySection reads a single configuration value, not an
// array (data-model's Scopes is an array, needed for EnableTokenAcquisitionToCallDownstreamApi
// and ApiTokenHandler) — so the same scopes are also published here as one space-joined string,
// purely for the incremental-consent challenge (research.md addendum).
builder.Configuration["EventProgramsApi:ScopesForConsent"] = string.Join(' ', delegatedScopes);

// research.md R3: explicit [Authorize]/[AllowAnonymous] on the controller states its own
// per-action intent; no RequireAuthenticatedUser fallback policy is registered here.
builder.Services.AddAuthorization();

if (builder.Environment.IsEnvironment("UiTest"))
{
    // TEST-ONLY, and only under this one named environment (research.md R5 addendum):
    // EntraSample.Events.Web.UiTests drives the real create/edit/publish/cancel/delete flows
    // through a real dotnet-run process, which cannot complete an interactive Entra ID sign-in
    // without a live tenant. UiTestAuthenticationHandler authenticates every request as one
    // fixed identity; UiTestTokenAcquisition stands in for ITokenAcquisition. Never reached when
    // ASPNETCORE_ENVIRONMENT is Development or Production.
    builder.Services
        .AddAuthentication(UiTestAuthenticationHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, UiTestAuthenticationHandler>(
            UiTestAuthenticationHandler.SchemeName, _ => { });
    builder.Services.AddSingleton<ITokenAcquisition, UiTestTokenAcquisition>();
}
else
{
    builder.Services
        .AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
        .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection(AzureAdOptions.SectionName))
        .EnableTokenAcquisitionToCallDownstreamApi(delegatedScopes)
        .AddInMemoryTokenCaches(); // Dev/demo only — swap for AddDistributedTokenCaches in production (FR-010).

    // Lets TokensController read the raw ID token via HttpContext.GetTokenAsync for the
    // "My tokens" demo page — Microsoft.Identity.Web manages the API access token itself via
    // ITokenAcquisition/MSAL's cache regardless of this setting.
    builder.Services.Configure<OpenIdConnectOptions>(
        OpenIdConnectDefaults.AuthenticationScheme,
        options => options.SaveTokens = true);
}

// Every state-changing POST validates an anti-forgery token; a stale or duplicate submission
// is rejected as an invalid request, not silently re-executed (FR-117, research R7).
//
// AddMicrosoftIdentityUI() adds Microsoft.Identity.Web.UI's AccountController (SignIn/SignOut/
// Challenge) to this same MVC pipeline — no hand-written account controller (FR-002). It also
// ships three Razor Pages (AccessDenied/Error/SignedOut), but this app deliberately does not
// call AddRazorPages()/MapRazorPages() to reach them: registering Razor Pages reserves "page" as
// a route value everywhere in the app for ASP.NET Core's link generator, which collides with the
// catalogue's own pre-existing "page" query parameter (FR-101) and silently breaks its pager
// links. This app already has its own AccessDenied.cshtml/Error.cshtml (Phase 2); only the
// SignedOut confirmation page is lost, which does not affect sign-out itself completing (FR-003).
builder.Services.AddControllersWithViews(options =>
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
    .AddMicrosoftIdentityUI();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    // The coordinator never sees exception detail — it is logged, not shown (FR-116).
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

// 404s and friends re-execute into the error controller so they render as real pages with a
// way back (FR-115), not blank framework responses.
app.UseStatusCodePagesWithReExecute("/error/{0}");

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultControllerRoute();

// Diagnosable in seconds: compare these against the redirect URIs registered on the Web app's
// Entra ID app registration (quickstart.md §1) when sign-in redirects to the wrong place.
var azureAdOptions = app.Services.GetRequiredService<IOptions<AzureAdOptions>>().Value;
app.Logger.LogInformation(
    "Entra ID sign-in configured: Instance={Instance} TenantId={TenantId} ClientId={ClientId} " +
    "CallbackPath={CallbackPath} SignedOutCallbackPath={SignedOutCallbackPath}",
    azureAdOptions.Instance,
    azureAdOptions.TenantId,
    azureAdOptions.ClientId,
    azureAdOptions.CallbackPath,
    azureAdOptions.SignedOutCallbackPath);

app.Run();

/// <summary>
/// Web layer: the composition root's marker type, so
/// <c>WebApplicationFactory&lt;Program&gt;</c> can host the app in integration tests.
/// </summary>
public partial class Program;
