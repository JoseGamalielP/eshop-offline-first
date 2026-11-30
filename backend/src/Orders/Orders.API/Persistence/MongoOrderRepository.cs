using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Orders.API.Configuration;
using Orders.API.Domain;

namespace Orders.API.Persistence;

public sealed class MongoOrderRepository : IOrderRepository
{
    private readonly IMongoCollection<Order> _orders;
    private readonly IMongoCollection<BsonDocument> _orderDocuments;

    public MongoOrderRepository(IMongoClient mongoClient, IOptions<MongoDbOptions> options)
    {
        var mongoOptions = options.Value;
        var database = mongoClient.GetDatabase(mongoOptions.DatabaseName);
        _orders = database.GetCollection<Order>(mongoOptions.OrdersCollectionName);
        _orderDocuments = database.GetCollection<BsonDocument>(mongoOptions.OrdersCollectionName);
    }

    public async Task<Order?> GetByIdAsync(string id, CancellationToken cancellationToken) =>
        await _orders.Find(x => x.Id == id).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyCollection<Order>> GetAllAsync(CancellationToken cancellationToken) =>
        (await _orderDocuments.Find(_ => true)
            .Sort(Builders<BsonDocument>.Sort.Descending(nameof(Order.CreatedAt)))
            .ToListAsync(cancellationToken))
            .Select(ToOrder)
            .ToList()
            .AsReadOnly();

    public async Task<IReadOnlyCollection<Order>> GetByCustomerAsync(string customerId, CancellationToken cancellationToken) =>
        (await _orderDocuments.Find(Builders<BsonDocument>.Filter.Eq(nameof(Order.CustomerId), customerId))
            .Sort(Builders<BsonDocument>.Sort.Descending(nameof(Order.CreatedAt)))
            .ToListAsync(cancellationToken))
            .Select(ToOrder)
            .ToList()
            .AsReadOnly();

    public async Task<Order?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        await _orders.Find(x => x.IdempotencyKey == idempotencyKey).FirstOrDefaultAsync(cancellationToken);

    public async Task CreateAsync(Order order, CancellationToken cancellationToken) =>
        await _orders.InsertOneAsync(order, cancellationToken: cancellationToken);

    public async Task ReplaceAsync(Order order, CancellationToken cancellationToken) =>
        await _orders.ReplaceOneAsync(x => x.Id == order.Id, order, cancellationToken: cancellationToken);

    private static Order ToOrder(BsonDocument document)
    {
        var items = document.TryGetValue(nameof(Order.Items), out var itemsValue) && itemsValue.IsBsonArray
            ? itemsValue.AsBsonArray.Where(x => x.IsBsonDocument).Select(x => ToOrderItem(x.AsBsonDocument)).ToList()
            : [];

        var order = new Order
        {
            Id = GetString(document, "_id"),
            CustomerId = GetString(document, nameof(Order.CustomerId)),
            CustomerName = GetString(document, nameof(Order.CustomerName)),
            BasketId = GetString(document, nameof(Order.BasketId)),
            CreatedAt = GetDateTime(document, nameof(Order.CreatedAt)),
            Items = items,
            Subtotal = GetDecimal(document, nameof(Order.Subtotal)),
            Tax = GetDecimal(document, nameof(Order.Tax)),
            Total = GetDecimal(document, nameof(Order.Total)),
            IdempotencyKey = GetString(document, nameof(Order.IdempotencyKey))
        };

        var status = GetStatus(document, nameof(Order.Status));
        if (status != OrderStatus.Pending)
            order.ChangeStatus(status);

        return order;
    }

    private static OrderItem ToOrderItem(BsonDocument document) => new()
    {
        ProductId = Guid.TryParse(GetString(document, nameof(OrderItem.ProductId)), out var productId) ? productId : Guid.Empty,
        ProductName = GetString(document, nameof(OrderItem.ProductName)),
        Quantity = GetInt32(document, nameof(OrderItem.Quantity)),
        UnitPrice = GetDecimal(document, nameof(OrderItem.UnitPrice)),
        LineTotal = GetDecimal(document, nameof(OrderItem.LineTotal))
    };

    private static string GetString(BsonDocument document, string name)
    {
        if (!document.TryGetValue(name, out var value) || value.IsBsonNull)
            return string.Empty;

        return value.BsonType switch
        {
            BsonType.ObjectId => value.AsObjectId.ToString(),
            BsonType.String => value.AsString,
            _ => value.ToString() ?? string.Empty
        };
    }

    private static DateTime GetDateTime(BsonDocument document, string name)
    {
        if (!document.TryGetValue(name, out var value) || value.IsBsonNull)
            return DateTime.UtcNow;

        return value.BsonType == BsonType.DateTime ? value.ToUniversalTime() : DateTime.UtcNow;
    }

    private static OrderStatus GetStatus(BsonDocument document, string name)
    {
        var status = GetString(document, name);
        return Enum.TryParse<OrderStatus>(status, true, out var result) ? result : OrderStatus.Pending;
    }

    private static decimal GetDecimal(BsonDocument document, string name)
    {
        if (!document.TryGetValue(name, out var value) || value.IsBsonNull)
            return 0m;

        return value.BsonType switch
        {
            BsonType.Decimal128 => Decimal128.ToDecimal(value.AsDecimal128),
            BsonType.Double => Convert.ToDecimal(value.AsDouble),
            BsonType.Int32 => value.AsInt32,
            BsonType.Int64 => value.AsInt64,
            BsonType.String when decimal.TryParse(value.AsString, out var result) => result,
            _ => 0m
        };
    }

    private static int GetInt32(BsonDocument document, string name)
    {
        if (!document.TryGetValue(name, out var value) || value.IsBsonNull)
            return 0;

        return value.BsonType switch
        {
            BsonType.Int32 => value.AsInt32,
            BsonType.Int64 => Convert.ToInt32(value.AsInt64),
            BsonType.Double => Convert.ToInt32(value.AsDouble),
            BsonType.String when int.TryParse(value.AsString, out var result) => result,
            _ => 0
        };
    }
}
