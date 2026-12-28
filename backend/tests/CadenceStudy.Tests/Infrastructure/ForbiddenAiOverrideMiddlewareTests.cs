using System.Text;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Http;

namespace CadenceStudy.Tests.Infrastructure;

public class ForbiddenAiOverrideMiddlewareTests
{
    [Theory]
    [InlineData("X-Ai-Api-Key")]
    [InlineData("X-Ai-Base-Url")]
    [InlineData("X-Ai-Model")]
    public async Task InvokeAsync_RejectsForbiddenHeader_WithoutEchoingValue(string headerName)
    {
        var called = false;
        var middleware = new ForbiddenAiOverrideMiddleware(_ =>
        {
            called = true;
            return Task.CompletedTask;
        });

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Request.Headers[headerName] = "sk-super-secret-value";

        await middleware.InvokeAsync(context);

        Assert.False(called);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.DoesNotContain("sk-super-secret-value", body, StringComparison.Ordinal);
        Assert.Contains("ai_override_forbidden", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("?apiKey=secret")]
    [InlineData("?baseUrl=https://evil.com")]
    [InlineData("?model=gpt-99")]
    public async Task InvokeAsync_RejectsForbiddenQueryParam(string queryString)
    {
        var called = false;
        var middleware = new ForbiddenAiOverrideMiddleware(_ =>
        {
            called = true;
            return Task.CompletedTask;
        });

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Request.QueryString = new QueryString(queryString);

        await middleware.InvokeAsync(context);

        Assert.False(called);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_RejectsForbiddenJsonBodyField()
    {
        var called = false;
        var middleware = new ForbiddenAiOverrideMiddleware(_ =>
        {
            called = true;
            return Task.CompletedTask;
        });

        var bytes = Encoding.UTF8.GetBytes("""{"subject":"SQL","apiKey":"sk-secret"}""");
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Request.Method = HttpMethods.Post;
        context.Request.ContentType = "application/json";
        context.Request.ContentLength = bytes.Length;
        context.Request.Body = new MemoryStream(bytes);

        await middleware.InvokeAsync(context);

        Assert.False(called);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_AllowsCleanJsonRequest()
    {
        var called = false;
        var middleware = new ForbiddenAiOverrideMiddleware(_ =>
        {
            called = true;
            return Task.CompletedTask;
        });

        var bytes = Encoding.UTF8.GetBytes("""{"subject":"SQL","goal":"Master joins","dailyMinutes":30}""");
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.ContentType = "application/json";
        context.Request.ContentLength = bytes.Length;
        context.Request.Body = new MemoryStream(bytes);

        await middleware.InvokeAsync(context);

        Assert.True(called);
    }
}
