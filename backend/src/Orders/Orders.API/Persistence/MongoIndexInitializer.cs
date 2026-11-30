using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Orders.API.Configuration;
using Orders.API.Domain;

namespace Orders.API.Persistence;

public sealed class MongoIndexInitializer(IMongoClient mongoClient, IOptions<MongoDbOptions> options, ILogger<MongoIndexInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var mongoOptions = options.Value;
        var collection = mongoClient.GetDatabase(mongoOptions.DatabaseName).GetCollection<Order>(mongoOptions.OrdersCollectionName);

        var idempotencyIndex = new CreateIndexModel<Order>(
            Builders<Order>.IndexKeys.Ascending(x => x.IdempotencyKey),
            new CreateIndexOptions { Unique = true, Name = "ux_orders_idempotency_key" });

        var customerCreatedIndex = new CreateIndexModel<Order>(
            Builders<Order>.IndexKeys.Ascending(x => x.CustomerId).Descending(x => x.CreatedAt),
            new CreateIndexOptions { Name = "ix_orders_customer_created_at" });

        await collection.Indexes.CreateManyAsync([idempotencyIndex, customerCreatedIndex], cancellationToken);
        logger.LogInformation("Indices de Orders inicializados en MongoDB.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
