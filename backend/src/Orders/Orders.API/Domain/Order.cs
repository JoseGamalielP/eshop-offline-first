namespace Orders.API.Domain;

using MongoDB.Bson.Serialization.Attributes;

public sealed class Order
{
    [BsonId]
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string CustomerId { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string BasketId { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    [BsonRepresentation(MongoDB.Bson.BsonType.String)]
    public OrderStatus Status { get; private set; } = OrderStatus.Pending;
    public List<OrderItem> Items { get; init; } = [];
    [BsonRepresentation(MongoDB.Bson.BsonType.Decimal128)]
    public decimal Subtotal { get; init; }
    [BsonRepresentation(MongoDB.Bson.BsonType.Decimal128)]
    public decimal Tax { get; init; }
    [BsonRepresentation(MongoDB.Bson.BsonType.Decimal128)]
    public decimal Total { get; init; }
    public string IdempotencyKey { get; init; } = string.Empty;

    public static Order Create(string customerId, string basketId, IReadOnlyCollection<OrderItem> items, decimal taxRate, string idempotencyKey, string? customerName = null)
    {
        if (string.IsNullOrWhiteSpace(customerId))
            throw new OrderApiException("invalid_request", "El cliente es obligatorio.", StatusCodes.Status400BadRequest);
        if (string.IsNullOrWhiteSpace(basketId))
            throw new OrderApiException("invalid_request", "El basket es obligatorio.", StatusCodes.Status400BadRequest);
        if (items.Count == 0)
            throw new OrderApiException("basket_empty", "El carrito no contiene productos.", StatusCodes.Status400BadRequest);

        var subtotal = items.Sum(x => x.LineTotal);
        var tax = Math.Round(subtotal * taxRate, 2, MidpointRounding.AwayFromZero);

        return new Order
        {
            CustomerId = customerId.Trim(),
            CustomerName = string.IsNullOrWhiteSpace(customerName) ? customerId.Trim() : customerName.Trim(),
            BasketId = basketId.Trim(),
            CreatedAt = DateTime.UtcNow,
            Status = OrderStatus.Pending,
            Items = items.ToList(),
            Subtotal = subtotal,
            Tax = tax,
            Total = subtotal + tax,
            IdempotencyKey = idempotencyKey.Trim()
        };
    }

    public void ChangeStatus(OrderStatus nextStatus)
    {
        if (Status == nextStatus)
            return;

        var validTransition = Status == OrderStatus.Pending &&
            (nextStatus == OrderStatus.Confirmed || nextStatus == OrderStatus.Cancelled);

        if (!validTransition)
            throw new OrderApiException("invalid_status_transition", $"No se permite cambiar una orden de {Status} a {nextStatus}.", StatusCodes.Status409Conflict);

        Status = nextStatus;
    }
}
