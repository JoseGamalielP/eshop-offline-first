using FluentValidation;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using MongoDB.Driver;
using Orders.API.Application;
using Orders.API.Configuration;
using Orders.API.Infrastructure;
using Orders.API.Persistence;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

var portValue = Environment.GetEnvironmentVariable("PORT");
var port = int.TryParse(portValue, out var parsedPort) ? parsedPort : 8080;
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var mongoOptions = builder.Configuration.GetSection(MongoDbOptions.SectionName).Get<MongoDbOptions>() ?? new MongoDbOptions();
var basketOptions = builder.Configuration.GetSection(BasketApiOptions.SectionName).Get<BasketApiOptions>() ?? new BasketApiOptions();
var catalogOptions = builder.Configuration.GetSection(CatalogApiOptions.SectionName).Get<CatalogApiOptions>() ?? new CatalogApiOptions();
var allowedOrigins = GetAllowedOrigins(builder.Configuration);

if (builder.Environment.IsProduction())
{
    if (string.IsNullOrWhiteSpace(mongoOptions.ConnectionString))
        throw new InvalidOperationException("La conexion MongoDB de Orders.API no esta configurada.");

    if (string.IsNullOrWhiteSpace(basketOptions.BaseUrl))
        throw new InvalidOperationException("La URL de Basket.API no esta configurada.");
    if (!Uri.TryCreate(basketOptions.BaseUrl, UriKind.Absolute, out _))
        throw new InvalidOperationException("La URL de Basket.API debe ser absoluta, por ejemplo https://basket-api.up.railway.app.");

    if (string.IsNullOrWhiteSpace(catalogOptions.BaseUrl))
        throw new InvalidOperationException("La URL de Catalog.API no esta configurada.");
    if (!Uri.TryCreate(catalogOptions.BaseUrl, UriKind.Absolute, out _))
        throw new InvalidOperationException("La URL de Catalog.API debe ser absoluta, por ejemplo https://catalog-api.up.railway.app.");
}

builder.Services.Configure<MongoDbOptions>(builder.Configuration.GetSection(MongoDbOptions.SectionName));
builder.Services.Configure<BasketApiOptions>(builder.Configuration.GetSection(BasketApiOptions.SectionName));
builder.Services.Configure<CatalogApiOptions>(builder.Configuration.GetSection(CatalogApiOptions.SectionName));
builder.Services.Configure<OrderPricingOptions>(builder.Configuration.GetSection(OrderPricingOptions.SectionName));

builder.Services.AddCarter();
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddHealthChecks();

builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoOptions.ConnectionString));
builder.Services.AddSingleton<IOrderRepository, MongoOrderRepository>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddSingleton<OrderPdfService>();
builder.Services.AddHostedService<MongoIndexInitializer>();
builder.Services.AddTransient<ErrorHandlingMiddleware>();

builder.Services.AddHttpClient<IBasketClient, BasketClient>((_, client) =>
{
    if (!string.IsNullOrWhiteSpace(basketOptions.BaseUrl))
        client.BaseAddress = new Uri(basketOptions.BaseUrl);

    client.Timeout = TimeSpan.FromSeconds(Math.Max(basketOptions.TimeoutSeconds, 1));
});

builder.Services.AddHttpClient<ICatalogClient, CatalogClient>((_, client) =>
{
    if (!string.IsNullOrWhiteSpace(catalogOptions.BaseUrl))
        client.BaseAddress = new Uri(catalogOptions.BaseUrl);

    client.Timeout = TimeSpan.FromSeconds(Math.Max(catalogOptions.TimeoutSeconds, 1));
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseCors("Frontend");

app.MapOpenApi();
app.MapHealthChecks("/health", new HealthCheckOptions());
app.MapCarter();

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
