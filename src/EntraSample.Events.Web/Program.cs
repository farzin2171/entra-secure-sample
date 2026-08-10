using Autofac;
using Autofac.Extensions.DependencyInjection;
using EntraSample.Events.Client;
using EntraSample.Events.Web.Modules;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// Autofac is the composition root, matching the API host (Constitution Article V). Web-layer
// services live in WebModule; the typed API client stays in IServiceCollection because that is
// where IHttpClientFactory lives (research R9).
builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
    container.RegisterModule(new WebModule()));

// Fails at startup if EventsApi:BaseUrl is missing or relative (FR-118).
builder.Services.AddEventProgramApiClient(builder.Configuration);

// Every state-changing POST validates an anti-forgery token; a stale or duplicate submission
// is rejected as an invalid request, not silently re-executed (FR-117, research R7).
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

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

app.MapDefaultControllerRoute();

app.Run();

/// <summary>
/// Web layer: the composition root's marker type, so
/// <c>WebApplicationFactory&lt;Program&gt;</c> can host the app in integration tests.
/// </summary>
public partial class Program;
