using System.Text.Json.Serialization;
using Horizonte.Api.Auth;
using Horizonte.Api.Data;
using Horizonte.Api.Errors;
using Horizonte.Api.Forecasting;
using Horizonte.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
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

var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException("Setting 'Jwt:Secret' is missing.");
var tokens = new JwtTokens(jwtSecret);
builder.Services.AddScoped<PaymentCommitmentService>();
builder.Services.AddSingleton<ForecastService>();
builder.Services.AddSingleton(tokens);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(tokens.ConfigureValidation);
builder.Services.AddAuthorization();

builder.Services.AddControllers(options =>
    {
        // Validation errors are reported with the JSON field names ("amount"), the ones the web already uses.
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
        ApiErrors.UseSpanishMessages(options.ModelBindingMessageProvider);
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict; // "10" is text, not a number
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Same automatic 400 answer as always, after tidying up the errors of an unreadable body.
        var answerWith400 = options.InvalidModelStateResponseFactory;
        options.InvalidModelStateResponseFactory = context =>
        {
            ApiErrors.TranslateUnreadableBody(context);
            return answerWith400(context);
        };
    });

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ApiErrors.SetSpanishTitle);
builder.Services.AddExceptionHandler<ConflictExceptionHandler>();

var app = builder.Build();

// The schema comes only from versioned migrations, applied every time the API starts.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<HorizonteDbContext>();
    await db.Database.MigrateAsync();

    if (app.Configuration.GetValue<bool>("SeedDemoData")) await DemoData.SeedAsync(db, DateOnly.FromDateTime(DateTime.UtcNow));
}

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // A request the server itself rejects (a body that is too large, for example) keeps its status instead of 500.
    StatusCodeSelector = exception => exception is BadHttpRequestException rejected
        ? rejected.StatusCode
        : StatusCodes.Status500InternalServerError
});
app.UseStatusCodePages(); // gives 401, 403 and 404 a ProblemDetails body too
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/api/health", new HealthCheckOptions
{
    // JSON in both cases: {"status":"Healthy"} when it works and ProblemDetails when it does not.
    ResponseWriter = (context, report) => context.Response.StatusCode == StatusCodes.Status200OK
        ? context.Response.WriteAsJsonAsync(new { status = report.Status.ToString() })
        : Results.Problem(statusCode: context.Response.StatusCode).ExecuteAsync(context)
});
app.MapControllers().RequireAuthorization(); // every controller needs a login unless it says [AllowAnonymous]

app.Run();
