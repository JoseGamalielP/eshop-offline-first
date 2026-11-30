namespace Orders.API.Configuration;

public sealed class MongoDbOptions
{
    public const string SectionName = "MongoDb";
    public string ConnectionString { get; init; } = string.Empty;
    public string DatabaseName { get; init; } = "OrdersDb";
    public string OrdersCollectionName { get; init; } = "orders";
}
