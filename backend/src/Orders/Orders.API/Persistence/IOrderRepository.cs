using Orders.API.Domain;

namespace Orders.API.Persistence;

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<Order>> GetAllAsync(CancellationToken cancellationToken);
    Task<IReadOnlyCollection<Order>> GetByCustomerAsync(string customerId, CancellationToken cancellationToken);
    Task<Order?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);
    Task CreateAsync(Order order, CancellationToken cancellationToken);
    Task ReplaceAsync(Order order, CancellationToken cancellationToken);
}
