    using Catalog.API.Behaviors;
using Catalog.API.Exceptions;

var builder = WebApplication.CreateBuilder(args);

var portValue = Environment.GetEnvironmentVariable("PORT");
var port = int.TryParse(portValue, out var parsedPort) ? parsedPort : 8080;
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var databaseConnection = builder.Configuration.GetConnectionString("Database");
var allowedOrigins = GetAllowedOrigins(builder.Configuration);

if (builder.Environment.IsProduction() && string.IsNullOrWhiteSpace(databaseConnection))
{
    throw new InvalidOperationException("La conexion PostgreSQL de Catalog.API no esta configurada.");
}

builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    cfg.AddOpenBehavior(typeof(ValidationBehaviors<,>));
});
builder.Services.AddCarter();

builder.Services.AddMarten(opts =>
{
    opts.Connection(databaseConnection!);
}).UseLightweightSessions();

builder.Services.AddHealthChecks();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddExceptionHandler<CustomExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseCors("Frontend");

//utilizamos carter como parte de minimal api
app.MapHealthChecks("/health");
app.MapCarter();
app.UseExceptionHandler(options => { });

app.Run();

static string[] GetAllowedOrigins(IConfiguration configuration)
{
    var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    var originsFromEnvironment = configuration["CORS_ALLOWED_ORIGINS"];

    if (!string.IsNullOrWhiteSpace(originsFromEnvironment))
    {
        origins = origins
            .Concat(originsFromEnvironment.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    return origins;
}
