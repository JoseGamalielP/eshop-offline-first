using Orders.API.Domain;

namespace Orders.API.Contracts;

public record CreateOrderRequest(string CustomerId, string BasketId, string? CustomerName = null);
public record ChangeOrderStatusRequest(string Status);
public record ErrorResponse(string Code, string Message);
public record OrderItemResponse(Guid ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal LineTotal);
public record OrderResponse(string Id, string CustomerId, string CustomerName, string BasketId, DateTime CreatedAt, OrderStatus Status, IReadOnlyCollection<OrderItemResponse> Items, decimal Subtotal, decimal Tax, decimal Total);
