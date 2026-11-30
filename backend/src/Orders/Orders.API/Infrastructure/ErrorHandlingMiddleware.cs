using FluentValidation;
using MongoDB.Driver;
using Orders.API.Contracts;
using Orders.API.Domain;

namespace Orders.API.Infrastructure;

public sealed class ErrorHandlingMiddleware(ILogger<ErrorHandlingMiddleware> logger) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            var (statusCode, code, message, logAsWarning) = ex switch
            {
                OrderApiException orderException => (orderException.StatusCode, orderException.Code, orderException.Message, true),
                ValidationException validationException => (StatusCodes.Status400BadRequest, "invalid_request", validationException.Errors.FirstOrDefault()?.ErrorMessage ?? "La solicitud no es valida.", true),
                MongoException => (StatusCodes.Status500InternalServerError, "mongodb_persistence_error", "No se pudo persistir o consultar la informacion de ordenes.", false),
                _ => (StatusCodes.Status500InternalServerError, "unexpected_error", "Ocurrio un error inesperado.", false)
            };

            if (logAsWarning)
                logger.LogWarning(ex, "Error controlado {Code} en {Path}", code, context.Request.Path);
            else
                logger.LogError(ex, "Error no controlado {Code} en {Path}", code, context.Request.Path);

            context.Response.StatusCode = statusCode;
            await context.Response.WriteAsJsonAsync(new ErrorResponse(code, message));
        }
    }
}
