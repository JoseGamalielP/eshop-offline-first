using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Orders.API.Configuration;
using Orders.API.Domain;

namespace Orders.API.Infrastructure;

public interface ICatalogClient
{
    Task<IReadOnlyDictionary<Guid, CatalogProductDto>> GetProductsByIdsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
}

public sealed class CatalogClient(HttpClient httpClient, IOptions<CatalogApiOptions> options, ILogger<CatalogClient> logger) : ICatalogClient
{
    public async Task<IReadOnlyDictionary<Guid, CatalogProductDto>> GetProductsByIdsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
            return new Dictionary<Guid, CatalogProductDto>();

        HttpResponseMessage response;

        try
        {
            var pageSize = Math.Max(options.Value.ProductLookupPageSize, productIds.Count);
            response = await httpClient.GetAsync($"/products?pageIndex=1&pageSize={pageSize}", cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException || ex is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Catalog.API no disponible al validar productos");
            throw new OrderApiException("catalog_unavailable", "Catalog.API no esta disponible temporalmente.", StatusCodes.Status503ServiceUnavailable);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new OrderApiException("catalog_unavailable", "Catalog.API no expone el catalogo de productos esperado.", StatusCodes.Status503ServiceUnavailable);

        if (!response.IsSuccessStatusCode)
            throw new OrderApiException("catalog_unavailable", "Catalog.API respondio con un error temporal.", StatusCodes.Status503ServiceUnavailable);

        var payload = await response.Content.ReadFromJsonAsync<GetProductsResponseDto>(JsonSerializerOptions.Web, cancellationToken);
        var products = payload?.Data ?? [];
        return products
            .Where(x => productIds.Contains(x.Id))
            .GroupBy(x => x.Id)
            .ToDictionary(x => x.Key, x => x.First());
    }
}

public sealed record GetProductsResponseDto(int PageIndex, int PageSize, long Count, IReadOnlyCollection<CatalogProductDto> Data);
public sealed record CatalogProductDto(Guid Id, string Name, decimal Price);
