using System.Text.Json.Serialization;
using LoanDesk.Api.Auth;
using LoanDesk.Api.Errors;
using LoanDesk.Api.Hosting;
using LoanDesk.Api.OpenApi;
using LoanDesk.Application;
using LoanDesk.Infrastructure;
using LoanDesk.Infrastructure.DemoData;
using LoanDesk.Infrastructure.Identity;
using LoanDesk.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Read from appsettings / user-secrets / environment variables (Azure App Service).
var connectionString = builder.Configuration.GetConnectionString("LoanDesk")
    ?? throw new InvalidOperationException("Connection string 'LoanDesk' is not configured.");

// Uploaded PDFs: a folder outside wwwroot (relative paths are relative to the project folder).
var documentStorageRoot = Path.Combine(
    builder.Environment.ContentRootPath,
    builder.Configuration["DocumentStorage:RootPath"] ?? "App_Data/uploads");

// ----- Service registration (dependency injection container) -----
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddControllers()
    // Enums as text in JSON ("PendingApproval", not 4) - readable and safe if the enum order changes.
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails(); // RFC 7807 error bodies (NFR-06)
builder.Services.AddExceptionHandler<ApiExceptionHandler>(); // domain exceptions -> 400/404/409
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString, documentStorageRoot);
builder.Services.AddLoanDeskAuth();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<LoanDeskDbContext>(); // /health also checks the database connection

var app = builder.Build();

// ----- HTTP request pipeline (middleware runs in this order for every request) -----
app.UseExceptionHandler();   // runs ApiExceptionHandler; anything else -> 500 ProblemDetails, no stack trace
app.UseStatusCodePages();    // empty 401/403/404 responses -> ProblemDetails body

app.UseSecurityHeaders();    // nosniff, Content-Security-Policy, framing and referrer rules
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();           // browsers remember to use HTTPS only (sent on HTTPS responses)
}

if (app.Environment.IsDevelopment())
{
    // Placed before authentication: the Swagger UI page itself is public in Development.
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "LoanDesk API v1"));
}

app.UseHttpsRedirection();

// The built React app (wwwroot). Placed before authentication: the page and its files are
// public; the data comes from the API, which requires a token.
app.UseDefaultFiles();
app.UseStaticFiles();
// Routing explicitly AFTER static files: otherwise routing runs first, picks the 404 fallback
// for file paths, and the static file middleware skips requests that already have an endpoint.
app.UseRouting();

app.UseAuthentication();     // who are you? (reads the JWT)
app.UseAuthorization();      // are you allowed? (policies, fallback policy)

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}
app.MapWebAppFallback();     // deep links in the React app; never /api, /openapi or /swagger

if (DemoDataSettings.ShouldSeed(app.Environment, app.Configuration))
{
    using var scope = app.Services.CreateScope();
    // Fictional demo data: in Development, and on the Azure demo site (DemoData:Enabled).
    await scope.ServiceProvider.GetRequiredService<DemoUserSeeder>()
        .SeedAsync(app.Configuration["DemoUsers:Password"]);
    await scope.ServiceProvider.GetRequiredService<DemoApplicationSeeder>().SeedAsync();
}

app.Run();
