using Horizonte.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var configuredConnection = builder.Configuration.GetConnectionString("Horizonte")
    ?? throw new InvalidOperationException("Connection string 'Horizonte' is missing.");

// Npgsql 10 tries Kerberos (GSS) encryption first, but the official .NET images do not include Kerberos.
// We turn it off here, once, so it applies to Docker, local development and tests.
var connectionString = new NpgsqlConnectionStringBuilder(configuredConnection)
{
    GssEncryptionMode = GssEncryptionMode.Disable
}.ConnectionString;

builder.Services.AddDbContext<HorizonteDbContext>(options => options.UseNpgsql(connectionString));

// This check opens a real connection, so "Healthy" means the API and the database are both up.
builder.Services.AddHealthChecks().AddDbContextCheck<HorizonteDbContext>("database");

var app = builder.Build();

app.MapHealthChecks("/api/health");

app.Run();
