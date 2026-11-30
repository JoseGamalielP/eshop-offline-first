namespace Orders.API.Configuration;

public sealed class BasketApiOptions
{
    public const string SectionName = "BasketApi";
    public string BaseUrl { get; init; } = string.Empty;
    public int TimeoutSeconds { get; init; } = 10;
}
