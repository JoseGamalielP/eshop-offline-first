namespace Orders.API.Domain;

using MongoDB.Bson.Serialization.Attributes;

public sealed class OrderItem
{
    [BsonRepresentation(MongoDB.Bson.BsonType.String)]
    public Guid ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public int Quantity { get; init; }
    [BsonRepresentation(MongoDB.Bson.BsonType.Decimal128)]
    public decimal UnitPrice { get; init; }
    [BsonRepresentation(MongoDB.Bson.BsonType.Decimal128)]
    public decimal LineTotal { get; init; }

    public static OrderItem Create(Guid productId, string productName, int quantity, decimal unitPrice)
    {
        if (productId == Guid.Empty)
            throw new OrderApiException("invalid_product", "El identificador del producto debe ser valido.", StatusCodes.Status400BadRequest);
        if (string.IsNullOrWhiteSpace(productName))
            throw new OrderApiException("invalid_product", "El nombre del producto es obligatorio.", StatusCodes.Status400BadRequest);
        if (quantity <= 0)
            throw new OrderApiException("invalid_quantity", "La cantidad debe ser mayor que cero.", StatusCodes.Status400BadRequest);
        if (unitPrice < 0)
            throw new OrderApiException("invalid_price", "El precio no puede ser negativo.", StatusCodes.Status400BadRequest);

        return new OrderItem
        {
            ProductId = productId,
            ProductName = productName.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            LineTotal = quantity * unitPrice
        };
    }
}
