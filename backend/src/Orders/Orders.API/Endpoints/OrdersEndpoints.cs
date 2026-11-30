using FluentValidation;
using Microsoft.OpenApi.Models;
using Orders.API.Application;
using Orders.API.Contracts;
using Orders.API.Domain;

namespace Orders.API.Endpoints;

public sealed class OrdersEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders").WithTags("Orders");

        group.MapPost("/", async (CreateOrderRequest request, HttpRequest httpRequest, OrderService service, IValidator<CreateOrderRequest> validator, CancellationToken cancellationToken) =>
        {
            await validator.ValidateAndThrowAsync(request, cancellationToken);
            var idempotencyKey = httpRequest.Headers["Idempotency-Key"].ToString();
            var result = await service.CreateOrderAsync(request.CustomerId, request.BasketId, request.CustomerName, idempotencyKey, cancellationToken);
            var response = result.Order.ToResponse();
            return result.Created
                ? Results.Created($"/api/orders/{response.Id}", response)
                : Results.Ok(response);
        })
        .WithName("CreateOrder")
        .Produces<OrderResponse>(StatusCodes.Status201Created)
        .Produces<OrderResponse>(StatusCodes.Status200OK)
        .Produces<ErrorResponse>(StatusCodes.Status400BadRequest)
        .Produces<ErrorResponse>(StatusCodes.Status404NotFound)
        .Produces<ErrorResponse>(StatusCodes.Status409Conflict)
        .Produces<ErrorResponse>(StatusCodes.Status503ServiceUnavailable)
        .Produces<ErrorResponse>(StatusCodes.Status500InternalServerError)
        .WithOpenApi(operation =>
        {
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "Idempotency-Key",
                In = ParameterLocation.Header,
                Required = true,
                Description = "Clave unica por intento logico de compra. Reintentos con la misma solicitud devuelven la orden existente.",
                Schema = new OpenApiSchema { Type = "string", MaxLength = 100 }
            });

            return operation;
        })
        .WithSummary("Crear orden")
        .WithDescription("Crea una orden desde el basket indicado. Requiere header Idempotency-Key; los reintentos equivalentes devuelven 200 OK con la orden existente.");

        group.MapGet("/", async (OrderService service, CancellationToken cancellationToken) =>
        {
            var orders = await service.GetAllAsync(cancellationToken);
            return Results.Ok(orders.Select(x => x.ToResponse()).ToList());
        })
        .WithName("GetOrders")
        .Produces<IEnumerable<OrderResponse>>(StatusCodes.Status200OK)
        .Produces<ErrorResponse>(StatusCodes.Status500InternalServerError)
        .WithSummary("Consultar todas las ordenes")
        .WithDescription("Devuelve todas las ordenes ordenadas de la mas reciente a la mas antigua.");

        group.MapGet("/{id}", async (string id, OrderService service, CancellationToken cancellationToken) =>
        {
            var order = await service.GetByIdAsync(id, cancellationToken);
            return Results.Ok(order.ToResponse());
        })
        .WithName("GetOrderById")
        .Produces<OrderResponse>(StatusCodes.Status200OK)
        .Produces<ErrorResponse>(StatusCodes.Status404NotFound)
        .Produces<ErrorResponse>(StatusCodes.Status500InternalServerError)
        .WithSummary("Consultar orden")
        .WithDescription("Devuelve la orden completa por identificador.");

        group.MapGet("/{id}/pdf", async (string id, OrderService service, CancellationToken cancellationToken) =>
        {
            var pdf = await service.GeneratePdfAsync(id, cancellationToken);
            return Results.File(pdf, "application/pdf", $"orden-{id}.pdf");
        })
        .WithName("GetOrderPdf")
        .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
        .Produces<ErrorResponse>(StatusCodes.Status404NotFound)
        .Produces<ErrorResponse>(StatusCodes.Status409Conflict)
        .Produces<ErrorResponse>(StatusCodes.Status500InternalServerError)
        .WithSummary("Generar PDF de orden")
        .WithDescription("Genera un comprobante PDF desde los datos persistidos de una orden confirmada.");

        group.MapGet("/customer/{customerId}", async (string customerId, OrderService service, CancellationToken cancellationToken) =>
        {
            var orders = await service.GetByCustomerAsync(customerId, cancellationToken);
            return Results.Ok(orders.Select(x => x.ToResponse()).ToList());
        })
        .WithName("GetOrdersByCustomer")
        .Produces<IEnumerable<OrderResponse>>(StatusCodes.Status200OK)
        .Produces<ErrorResponse>(StatusCodes.Status500InternalServerError)
        .WithSummary("Consultar ordenes del cliente")
        .WithDescription("Devuelve las ordenes del cliente ordenadas de la mas reciente a la mas antigua.");

        group.MapPatch("/{id}/status", async (string id, ChangeOrderStatusRequest request, OrderService service, IValidator<ChangeOrderStatusRequest> validator, CancellationToken cancellationToken) =>
        {
            await validator.ValidateAndThrowAsync(request, cancellationToken);
            var nextStatus = Enum.Parse<OrderStatus>(request.Status, true);
            var order = await service.ChangeStatusAsync(id, nextStatus, cancellationToken);
            return Results.Ok(order.ToResponse());
        })
        .WithName("ChangeOrderStatus")
        .Produces<OrderResponse>(StatusCodes.Status200OK)
        .Produces<ErrorResponse>(StatusCodes.Status400BadRequest)
        .Produces<ErrorResponse>(StatusCodes.Status404NotFound)
        .Produces<ErrorResponse>(StatusCodes.Status409Conflict)
        .Produces<ErrorResponse>(StatusCodes.Status500InternalServerError)
        .WithSummary("Cambiar estado")
        .WithDescription("Permite Pending -> Confirmed y Pending -> Cancelled. Las transiciones invalidas devuelven 409 Conflict.");
    }
}
