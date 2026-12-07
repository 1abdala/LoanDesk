using LoanDesk.Api.Auth;
using LoanDesk.Api.OpenApi;
using LoanDesk.Infrastructure;
using LoanDesk.Infrastructure.Identity;
using LoanDesk.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Read from appsettings / user-secrets / environment variables (Azure App Service).
var connectionString = builder.Configuration.GetConnectionString("LoanDesk")
    ?? throw new InvalidOperationException("Connection string 'LoanDesk' is not configured.");

// ----- Service registration (dependency injection container) -----
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddControllers();
builder.Services.AddProblemDetails(); // RFC 7807 error bodies (NFR-06)
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddLoanDeskAuth();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<LoanDeskDbContext>(); // /health also checks the database connection

var app = builder.Build();

// ----- HTTP request pipeline (middleware runs in this order for every request) -----
app.UseExceptionHandler();   // unhandled exceptions -> 500 ProblemDetails, no stack trace
app.UseStatusCodePages();    // empty 401/403/404 responses -> ProblemDetails body

if (app.Environment.IsDevelopment())
{
    // Placed before authentication: the Swagger UI page itself is public in Development.
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "LoanDesk API v1"));
}

app.UseHttpsRedirection();
app.UseAuthentication();     // who are you? (reads the JWT)
app.UseAuthorization();      // are you allowed? (policies, fallback policy)

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DemoUserSeeder>()
        .SeedAsync(app.Configuration["DemoUsers:Password"]);
}

app.Run();
