using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;
using Orders.API.Infrastructure;

namespace Orders.Tests;

public class ErrorHandlingMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_MongoException_ReturnsControlledInternalServerError()
    {
        var context = new DefaultHttpContext();
        var middleware = new ErrorHandlingMiddleware(NullLogger<ErrorHandlingMiddleware>.Instance);
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context, _ => throw new MongoException("internal mongo details"));

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Contains("mongodb_persistence_error", body);
        Assert.DoesNotContain("internal mongo details", body);
        Assert.DoesNotContain("MongoException", body);
    }
}
