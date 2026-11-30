using Basket.API.Data;
using Basket.API.Models;
using BuildingBlocks.Behaviors;
using BuildingBlocks.Exceptions.Handler;
using FluentValidation;
using Microsoft.Extensions.Caching.Distributed;

var builder = WebApplication.CreateBuilder(args);

var portValue = Environment.GetEnvironmentVariable("PORT");
var port = int.TryParse(portValue, out var parsedPort) ? parsedPort : 8080;
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var databaseConnection = builder.Configuration.GetConnectionString("Database");
var redisConnection = builder.Configuration.GetConnectionString("Redis");
var allowedOrigins = GetAllowedOrigins(builder.Configuration);

if (builder.Environment.IsProduction() && string.IsNullOrWhiteSpace(databaseConnection))
{
    throw new InvalidOperationException("La conexion PostgreSQL de Basket.API no esta configurada.");
}

if (builder.Environment.IsProduction() && string.IsNullOrWhiteSpace(redisConnection))
{
    throw new InvalidOperationException("La conexion Redis de Basket.API no esta configurada.");
}

builder.Services.AddCarter();
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
});
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

builder.Services.AddMarten(opts =>
{
    opts.Connection(databaseConnection!);
    opts.Schema.For<ShoppingCart>().Identity(x => x.UserName);
}).UseLightweightSessions();

builder.Services.AddScoped<IBasketRepository, BasketRepository>();

//aqui agregams el patron de dise�o decorador mediante la libreria scrutor, configuramos redis para cache distri
builder.Services.Decorate<IBasketRepository, CacheBasketRepository>();
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnection;
});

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
