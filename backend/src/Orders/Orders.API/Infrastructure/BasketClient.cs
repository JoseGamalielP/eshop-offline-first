using System.Net;
using System.Text.Json;
using Orders.API.Domain;

namespace Orders.API.Infrastructure;

public interface IBasketClient
{
    Task<ShoppingCartDto> GetBasketAsync(string basketId, CancellationToken cancellationToken);
}

public sealed class BasketClient(HttpClient httpClient, ILogger<BasketClient> logger) : IBasketClient
{
    public async Task<ShoppingCartDto> GetBasketAsync(string basketId, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;

        try
        {
            response = await httpClient.GetAsync($"/basket/{Uri.EscapeDataString(basketId)}", cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException || ex is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Basket.API no disponible al consultar basket {BasketId}", basketId);
            throw new OrderApiException("basket_unavailable", "Basket.API no esta disponible temporalmente.", StatusCodes.Status503ServiceUnavailable);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new OrderApiException("basket_not_found", "No se encontro el basket solicitado.", StatusCodes.Status404NotFound);

        if (!response.IsSuccessStatusCode)
            throw new OrderApiException("basket_unavailable", "Basket.API respondio con un error temporal.", StatusCodes.Status503ServiceUnavailable);

        var payload = await response.Content.ReadFromJsonAsync<GetBasketResponseDto>(JsonSerializerOptions.Web, cancellationToken);
        return payload?.Cart ?? throw new OrderApiException("basket_invalid", "Basket.API devolvio una respuesta invalida.", StatusCodes.Status400BadRequest);
    }
}

public sealed record GetBasketResponseDto(ShoppingCartDto Cart);
public sealed record ShoppingCartDto(string UserName, IReadOnlyCollection<ShoppingCartItemDto> Items, decimal TotalPrice);
public sealed record ShoppingCartItemDto(int Quantity, string? Color, decimal Price, Guid ProductId, string ProductName);
