namespace Orders.API.Configuration;

public sealed class CatalogApiOptions
{
    public const string SectionName = "CatalogApi";
    public string BaseUrl { get; init; } = string.Empty;
    public int TimeoutSeconds { get; init; } = 10;
    public int ProductLookupPageSize { get; init; } = 1000;
}
