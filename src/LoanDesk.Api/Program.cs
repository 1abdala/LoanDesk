using LoanDesk.Infrastructure;
using LoanDesk.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Read from appsettings / user-secrets / environment variables (Azure App Service).
var connectionString = builder.Configuration.GetConnectionString("LoanDesk")
    ?? throw new InvalidOperationException("Connection string 'LoanDesk' is not configured.");

// Service registration (dependency injection container).
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<LoanDeskDbContext>(); // /health also checks the database connection

var app = builder.Build();

// HTTP request pipeline (middleware runs in this order for every request).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
