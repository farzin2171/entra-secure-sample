using System.Text.Json.Serialization;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using EntraSample.Events.Api.Middleware;
using EntraSample.Events.Api.Security;
using EntraSample.Events.Data.Modules;
using EntraSample.Events.Data.Seeding;
using EntraSample.Events.Services.Authorization;
using EntraSample.Events.Services.Modules;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Autofac is the composition root. Layer registrations live in each layer's own module
// (Constitution Article V); Program.cs never touches ApplicationDbContext (Article II).
builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
{
    container.RegisterModule(new RepositoryModule(
        builder.Configuration["Events:DatabaseName"] ?? "EntraSampleEvents"));
    container.RegisterModule(new ServiceModule());

    // Phase 3 (research.md R2): overrides ServiceModule's AllowAllAuthorizationContext —
    // Autofac resolves the last registration for a given service, so this line, registered
    // here rather than inside ServiceModule, is what activates real Entra ID enforcement
    // without reshaping IEventProgramAuthorizationContext (Constitution Article VIII).
    container.RegisterType<EntraAuthorizationContext>()
        .As<IEventProgramAuthorizationContext>()
        .InstancePerLifetimeScope();
});

builder.Services.AddHttpContextAccessor();

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
        // Statuses travel as "draft" / "published" / "cancelled" per the API contract.
        new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase)));
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// FluentValidation auto-validation reports through ModelState, so the [ApiController]
// automatic 400 must carry the same problem `type` as exceptions mapped by the middleware —
// one consistent error shape for every failure (FR-017, Constitution Article VII).
builder.Services.Configure<ApiBehaviorOptions>(options =>
    options.InvalidModelStateResponseFactory = context =>
    {
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Type = ProblemDetailsExceptionMiddleware.ProblemTypeBase + "validation-error",
            Title = "One or more validation errors occurred",
        };

        return new BadRequestObjectResult(problem)
        {
            ContentTypes = { "application/problem+json" },
        };
    });
builder.Services.AddOpenApi(options =>
    // research.md R7: so the Scalar UI can attach a bearer token to try-it-out requests.
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
        };

        return Task.CompletedTask;
    }));

// Phase 3a (Constitution Article VIII): every endpoint requires a valid Entra ID token.
// FallbackPolicy applies to every action that carries no explicit authorization metadata of
// its own, so authentication is enforced globally from here even before per-action
// [RequiredScopeOrAppPermission] attributes exist (research.md R1).
if (builder.Environment.IsEnvironment("UiTest"))
{
    // TEST-ONLY, and only under this one named environment (research.md R5 addendum, feature
    // 004-web-entra-auth): EntraSample.Events.Web.UiTests drives this real process end to end
    // without a live Entra ID tenant. UiTestBearerAuthenticationHandler trusts whatever roles
    // claims the Web app's matching UiTestTokenAcquisition put in the bearer token, without
    // validating a signature. Never reached when ASPNETCORE_ENVIRONMENT is Development or
    // Production.
    builder.Services.AddAuthentication(UiTestBearerAuthenticationHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, UiTestBearerAuthenticationHandler>(
            UiTestBearerAuthenticationHandler.SchemeName, _ => { });
}
else
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));
}

builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

// Neither a bare 401 challenge nor a bare 403 forbid carries a response body by default;
// this decorator adds the same ProblemDetails shape every other error already uses (research.md R4).
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemDetailsAuthorizationResultHandler>();

var app = builder.Build();

// FR-018: the catalogue is demonstrable immediately. Seeding runs through the Data layer's
// seeder — Program.cs never touches ApplicationDbContext (Constitution Article II).
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<EventProgramSeeder>().SeedAsync();
}

app.UseMiddleware<ProblemDetailsExceptionMiddleware>();

app.UseAuthentication();
app.UseAuthorization();

// FR-019: the machine-readable OpenAPI document and the interactive Scalar page.
app.MapOpenApi();
app.MapScalarApiReference();

app.MapControllers();

app.Run();

/// <summary>
/// Api layer: the composition root's marker type, so
/// <c>WebApplicationFactory&lt;Program&gt;</c> can host the app in integration tests.
/// </summary>
public partial class Program;
