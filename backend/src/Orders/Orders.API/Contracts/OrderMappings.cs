using Orders.API.Domain;

namespace Orders.API.Contracts;

public static class OrderMappings
{
    public static OrderResponse ToResponse(this Order order)
    {
        var customerId = order.CustomerId ?? string.Empty;
        var customerName = string.IsNullOrWhiteSpace(order.CustomerName) ? customerId : order.CustomerName;
        var items = order.Items ?? [];

        return new OrderResponse(
            order.Id ?? string.Empty,
            customerId,
            customerName,
            order.BasketId ?? string.Empty,
            order.CreatedAt,
            order.Status,
            items.Select(x => new OrderItemResponse(x.ProductId, x.ProductName ?? string.Empty, x.Quantity, x.UnitPrice, x.LineTotal)).ToList(),
            order.Subtotal,
            order.Tax,
            order.Total);
    }
}
