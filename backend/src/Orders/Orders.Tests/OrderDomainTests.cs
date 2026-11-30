using Orders.API.Domain;

namespace Orders.Tests;

public class OrderDomainTests
{
    [Fact]
    public void Create_CalculatesTotalsWithConfiguredTax()
    {
        var items = new[]
        {
            OrderItem.Create(Guid.NewGuid(), "Product", 2, 10m)
        };

        var order = Order.Create("cliente", "cliente", items, 0.18m, "key-1");

        Assert.Equal(20m, order.Subtotal);
        Assert.Equal(3.60m, order.Tax);
        Assert.Equal(23.60m, order.Total);
        Assert.Equal(OrderStatus.Pending, order.Status);
    }

    [Fact]
    public void CreateItem_RejectsInvalidQuantity()
    {
        var exception = Assert.Throws<OrderApiException>(() => OrderItem.Create(Guid.NewGuid(), "Product", 0, 10m));

        Assert.Equal("invalid_quantity", exception.Code);
    }

    [Fact]
    public void ChangeStatus_AllowsPendingToConfirmed()
    {
        var order = Order.Create("cliente", "cliente", [OrderItem.Create(Guid.NewGuid(), "Product", 1, 10m)], 0.18m, "key-2");

        order.ChangeStatus(OrderStatus.Confirmed);

        Assert.Equal(OrderStatus.Confirmed, order.Status);
    }

    [Fact]
    public void ChangeStatus_RejectsFinalStateTransition()
    {
        var order = Order.Create("cliente", "cliente", [OrderItem.Create(Guid.NewGuid(), "Product", 1, 10m)], 0.18m, "key-3");
        order.ChangeStatus(OrderStatus.Cancelled);

        var exception = Assert.Throws<OrderApiException>(() => order.ChangeStatus(OrderStatus.Confirmed));

        Assert.Equal("invalid_status_transition", exception.Code);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }
}
