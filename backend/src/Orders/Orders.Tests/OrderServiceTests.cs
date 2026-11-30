using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orders.API.Application;
using Orders.API.Configuration;
using Orders.API.Domain;
using Orders.API.Infrastructure;
using Orders.API.Persistence;

namespace Orders.Tests;

public class OrderServiceTests
{
    [Fact]
    public async Task CreateOrder_CreatesValidOrderFromCatalogSnapshot()
    {
        var productId = Guid.NewGuid();
        var repository = new InMemoryOrderRepository();
        var service = CreateService(repository, CreateBasket(productId), [new CatalogProductDto(productId, "Catalog Product", 12.50m)]);

        var result = await service.CreateOrderAsync("cliente", "cliente", null, "key-create", CancellationToken.None);

        Assert.True(result.Created);
        Assert.Single(repository.Orders);
        Assert.Equal("Catalog Product", result.Order.Items[0].ProductName);
        Assert.Equal("cliente", result.Order.CustomerName);
        Assert.Equal(12.50m, result.Order.Items[0].UnitPrice);
        Assert.Equal(25m, result.Order.Subtotal);
        Assert.Equal(29.50m, result.Order.Total);
    }

    [Fact]
    public async Task CreateOrder_RejectsEmptyBasket()
    {
        var service = CreateService(new InMemoryOrderRepository(), new ShoppingCartDto("cliente", [], 0), []);

        var exception = await Assert.ThrowsAsync<OrderApiException>(() => service.CreateOrderAsync("cliente", "cliente", null, "key-empty", CancellationToken.None));

        Assert.Equal("basket_empty", exception.Code);
        Assert.Equal(StatusCodes.Status400BadRequest, exception.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_RejectsProductMissingFromCatalog()
    {
        var productId = Guid.NewGuid();
        var service = CreateService(new InMemoryOrderRepository(), CreateBasket(productId), []);

        var exception = await Assert.ThrowsAsync<OrderApiException>(() => service.CreateOrderAsync("cliente", "cliente", null, "key-missing", CancellationToken.None));

        Assert.Equal("product_not_found", exception.Code);
        Assert.Equal(StatusCodes.Status400BadRequest, exception.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_RepeatedIdempotencyKeyReturnsExistingOrder()
    {
        var productId = Guid.NewGuid();
        var repository = new InMemoryOrderRepository();
        var service = CreateService(repository, CreateBasket(productId), [new CatalogProductDto(productId, "Product", 10m)]);

        var first = await service.CreateOrderAsync("cliente", "cliente", null, "same-key", CancellationToken.None);
        var second = await service.CreateOrderAsync("cliente", "cliente", null, "same-key", CancellationToken.None);

        Assert.True(first.Created);
        Assert.False(second.Created);
        Assert.Equal(first.Order.Id, second.Order.Id);
        Assert.Single(repository.Orders);
    }

    [Fact]
    public async Task CreateOrder_ReusingKeyWithDifferentRequestReturnsConflict()
    {
        var productId = Guid.NewGuid();
        var repository = new InMemoryOrderRepository();
        var service = CreateService(repository, CreateBasket(productId), [new CatalogProductDto(productId, "Product", 10m)]);

        await service.CreateOrderAsync("cliente", "cliente", null, "conflict-key", CancellationToken.None);

        var exception = await Assert.ThrowsAsync<OrderApiException>(() => service.CreateOrderAsync("otro", "otro", null, "conflict-key", CancellationToken.None));

        Assert.Equal("idempotency_conflict", exception.Code);
        Assert.Equal(StatusCodes.Status409Conflict, exception.StatusCode);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsOrders()
    {
        var productId = Guid.NewGuid();
        var repository = new InMemoryOrderRepository();
        var service = CreateService(repository, CreateBasket(productId), [new CatalogProductDto(productId, "Product", 10m)]);
        await service.CreateOrderAsync("cliente", "cliente", null, "list-key", CancellationToken.None);

        var orders = await service.GetAllAsync(CancellationToken.None);

        Assert.Single(orders);
    }

    [Fact]
    public async Task GeneratePdfAsync_ConfirmedOrder_ReturnsPdfBytes()
    {
        var productId = Guid.NewGuid();
        var repository = new InMemoryOrderRepository();
        var service = CreateService(repository, CreateBasket(productId), [new CatalogProductDto(productId, "Product", 10m)]);
        var result = await service.CreateOrderAsync("cliente", "cliente", null, "pdf-key", CancellationToken.None);
        await service.ChangeStatusAsync(result.Order.Id, OrderStatus.Confirmed, CancellationToken.None);

        var pdf = await service.GeneratePdfAsync(result.Order.Id, CancellationToken.None);

        Assert.NotEmpty(pdf);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdf[..4]));
    }

    [Fact]
    public async Task GeneratePdfAsync_MissingOrder_ReturnsNotFound()
    {
        var service = CreateService(new InMemoryOrderRepository(), new ShoppingCartDto("cliente", [], 0), []);

        var exception = await Assert.ThrowsAsync<OrderApiException>(() => service.GeneratePdfAsync("missing", CancellationToken.None));

        Assert.Equal("order_not_found", exception.Code);
        Assert.Equal(StatusCodes.Status404NotFound, exception.StatusCode);
    }

    [Fact]
    public async Task GeneratePdfAsync_PendingOrder_ReturnsConflict()
    {
        var productId = Guid.NewGuid();
        var repository = new InMemoryOrderRepository();
        var service = CreateService(repository, CreateBasket(productId), [new CatalogProductDto(productId, "Product", 10m)]);
        var result = await service.CreateOrderAsync("cliente", "cliente", null, "pending-pdf-key", CancellationToken.None);

        var exception = await Assert.ThrowsAsync<OrderApiException>(() => service.GeneratePdfAsync(result.Order.Id, CancellationToken.None));

        Assert.Equal("order_not_confirmed", exception.Code);
        Assert.Equal(StatusCodes.Status409Conflict, exception.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_ConfirmedToConfirmed_KeepsFinalStateAsNoOp()
    {
        var productId = Guid.NewGuid();
        var repository = new InMemoryOrderRepository();
        var service = CreateService(repository, CreateBasket(productId), [new CatalogProductDto(productId, "Product", 10m)]);
        var result = await service.CreateOrderAsync("cliente", "cliente", null, "confirm-twice-key", CancellationToken.None);

        var confirmed = await service.ChangeStatusAsync(result.Order.Id, OrderStatus.Confirmed, CancellationToken.None);
        var second = await service.ChangeStatusAsync(result.Order.Id, OrderStatus.Confirmed, CancellationToken.None);

        Assert.Equal(OrderStatus.Confirmed, confirmed.Status);
        Assert.Equal(OrderStatus.Confirmed, second.Status);
    }

    private static OrderService CreateService(InMemoryOrderRepository repository, ShoppingCartDto basket, IReadOnlyCollection<CatalogProductDto> products) =>
        new(
            repository,
            new FakeBasketClient(basket),
            new FakeCatalogClient(products),
            new OrderPdfService(),
            Options.Create(new OrderPricingOptions { TaxRate = 0.18m }),
            NullLogger<OrderService>.Instance);

    private static ShoppingCartDto CreateBasket(Guid productId) =>
        new("cliente", [new ShoppingCartItemDto(2, null, 99m, productId, "Manipulated Product")], 198m);

    private sealed class FakeBasketClient(ShoppingCartDto basket) : IBasketClient
    {
        public Task<ShoppingCartDto> GetBasketAsync(string basketId, CancellationToken cancellationToken) => Task.FromResult(basket);
    }

    private sealed class FakeCatalogClient(IReadOnlyCollection<CatalogProductDto> products) : ICatalogClient
    {
        public Task<IReadOnlyDictionary<Guid, CatalogProductDto>> GetProductsByIdsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, CatalogProductDto>>(products.Where(x => productIds.Contains(x.Id)).ToDictionary(x => x.Id));
    }

    private sealed class InMemoryOrderRepository : IOrderRepository
    {
        private readonly List<Order> _orders = [];

        public IReadOnlyCollection<Order> Orders => _orders;

        public Task<Order?> GetByIdAsync(string id, CancellationToken cancellationToken) =>
            Task.FromResult(_orders.FirstOrDefault(x => x.Id == id));

        public Task<IReadOnlyCollection<Order>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<Order>>(_orders.OrderByDescending(x => x.CreatedAt).ToList());

        public Task<IReadOnlyCollection<Order>> GetByCustomerAsync(string customerId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<Order>>(_orders.Where(x => x.CustomerId == customerId).ToList());

        public Task<Order?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
            Task.FromResult(_orders.FirstOrDefault(x => x.IdempotencyKey == idempotencyKey));

        public Task CreateAsync(Order order, CancellationToken cancellationToken)
        {
            _orders.Add(order);
            return Task.CompletedTask;
        }

        public Task ReplaceAsync(Order order, CancellationToken cancellationToken)
        {
            var index = _orders.FindIndex(x => x.Id == order.Id);
            if (index >= 0)
                _orders[index] = order;

            return Task.CompletedTask;
        }
    }
}
