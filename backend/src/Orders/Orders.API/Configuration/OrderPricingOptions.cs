namespace Orders.API.Configuration;

public sealed class OrderPricingOptions
{
    public const string SectionName = "OrderPricing";
    public decimal TaxRate { get; init; } = 0.18m;
}
