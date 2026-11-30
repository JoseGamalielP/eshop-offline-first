using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Orders.API.Configuration;
using Orders.API.Domain;
using Orders.API.Infrastructure;
using Orders.API.Persistence;

namespace Orders.API.Application;

public sealed class OrderService(IOrderRepository repository, IBasketClient basketClient, ICatalogClient catalogClient, OrderPdfService pdfService, IOptions<OrderPricingOptions> pricingOptions, ILogger<OrderService> logger)
{
    public async Task<(Order Order, bool Created)> CreateOrderAsync(string customerId, string basketId, string? customerName, string idempotencyKey, CancellationToken cancellationToken)
    {
        ValidateIdempotencyKey(idempotencyKey);

        var existing = await repository.GetByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
        if (existing is not null)
        {
            if (!string.Equals(existing.CustomerId, customerId, StringComparison.Ordinal) || !string.Equals(existing.BasketId, basketId, StringComparison.Ordinal))
                throw new OrderApiException("idempotency_conflict", "La Idempotency-Key ya fue usada con otra solicitud.", StatusCodes.Status409Conflict);

            return (existing, false);
        }

        var basket = await basketClient.GetBasketAsync(basketId, cancellationToken);
        if (!string.Equals(basket.UserName, customerId, StringComparison.Ordinal))
            throw new OrderApiException("basket_customer_mismatch", "El basket no corresponde al cliente indicado.", StatusCodes.Status409Conflict);

        if (basket.Items.Count == 0)
            throw new OrderApiException("basket_empty", "El carrito no contiene productos.", StatusCodes.Status400BadRequest);

        var catalogProducts = await catalogClient.GetProductsByIdsAsync(basket.Items.Select(x => x.ProductId).Distinct().ToList(), cancellationToken);
        var items = basket.Items.Select(x =>
        {
            if (!catalogProducts.TryGetValue(x.ProductId, out var product))
                throw new OrderApiException("product_not_found", $"El producto {x.ProductId} no existe en Catalog.API.", StatusCodes.Status400BadRequest);

            return OrderItem.Create(product.Id, product.Name, x.Quantity, product.Price);
        }).ToList();
        var order = Order.Create(customerId, basketId, items, pricingOptions.Value.TaxRate, idempotencyKey, customerName);

        try
        {
            await repository.CreateAsync(order, cancellationToken);
            logger.LogInformation("Orden {OrderId} creada para cliente {CustomerId}", order.Id, order.CustomerId);
            return (order, true);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            var duplicate = await repository.GetByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
            if (duplicate is null)
                throw;

            if (!string.Equals(duplicate.CustomerId, customerId, StringComparison.Ordinal) || !string.Equals(duplicate.BasketId, basketId, StringComparison.Ordinal))
                throw new OrderApiException("idempotency_conflict", "La Idempotency-Key ya fue usada con otra solicitud.", StatusCodes.Status409Conflict);

            return (duplicate, false);
        }
    }

    public async Task<Order> GetByIdAsync(string id, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(id, cancellationToken) ?? throw new OrderApiException("order_not_found", "No se encontro la orden solicitada.", StatusCodes.Status404NotFound);

    public Task<IReadOnlyCollection<Order>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public Task<IReadOnlyCollection<Order>> GetByCustomerAsync(string customerId, CancellationToken cancellationToken) =>
        repository.GetByCustomerAsync(customerId, cancellationToken);

    public async Task<byte[]> GeneratePdfAsync(string id, CancellationToken cancellationToken)
    {
        var order = await GetByIdAsync(id, cancellationToken);
        if (order.Status != OrderStatus.Confirmed)
            throw new OrderApiException("order_not_confirmed", "Confirma la orden antes de generar el comprobante PDF.", StatusCodes.Status409Conflict);

        return pdfService.Generate(order);
    }

    public async Task<Order> ChangeStatusAsync(string id, OrderStatus nextStatus, CancellationToken cancellationToken)
    {
        var order = await GetByIdAsync(id, cancellationToken);
        order.ChangeStatus(nextStatus);
        await repository.ReplaceAsync(order, cancellationToken);
        return order;
    }

    private static void ValidateIdempotencyKey(string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new OrderApiException("idempotency_key_required", "El header Idempotency-Key es obligatorio.", StatusCodes.Status400BadRequest);
        if (idempotencyKey.Length > 100)
            throw new OrderApiException("idempotency_key_invalid", "El header Idempotency-Key no debe superar 100 caracteres.", StatusCodes.Status400BadRequest);
    }
}
