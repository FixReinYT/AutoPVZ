using System.Security.Cryptography;
using System.Text;
using AutoPVZ.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace AutoPVZ.Server;

public sealed class ServerHost : IAsyncDisposable
{
    private readonly DemoStore _store = new();
    private WebApplication? _app;

    public string PairingKey { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
    public bool IsRunning => _app is not null;

    public async Task StartAsync()
    {
        if (_app is not null) return;

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://0.0.0.0:5080");
        builder.Services.AddSingleton(_store);
        var app = builder.Build();

        app.Use(async (context, next) =>
        {
            if (context.Request.Path.Equals("/api/health", StringComparison.OrdinalIgnoreCase))
            {
                await next();
                return;
            }

            var supplied = context.Request.Headers["X-AutoPVZ-Key"].ToString();
            var expectedBytes = Encoding.UTF8.GetBytes(PairingKey);
            var suppliedBytes = Encoding.UTF8.GetBytes(supplied);
            if (!CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new ApiMessage(false, "Неверный ключ подключения."));
                return;
            }

            await next();
        });

        app.MapGet("/api/health", () => Results.Ok(new { status = "online", app = "AutoPVZ Server" }));
        app.MapGet("/api/orders", (DemoStore store) => Results.Ok(store.GetOrders()));
        app.MapGet("/api/events", (DemoStore store) => Results.Ok(store.GetEvents()));
        app.MapGet("/api/demo/latest", (DemoStore store) =>
        {
            var order = store.GetLatestOrder();
            IResult result = order is null ? Results.NotFound() : Results.Ok(order);
            return result;
        });
        app.MapGet("/api/orders/{id}", (string id, DemoStore store) =>
        {
            var order = store.GetOrder(id);
            IResult result = order is null ? Results.NotFound() : Results.Ok(order);
            return result;
        });
        app.MapPost("/api/orders", (CreateOrderRequest request, DemoStore store) =>
        {
            var result = store.Create(request);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        app.MapPost("/api/terminal/customer-scan", (ScanRequest request, DemoStore store) =>
        {
            var result = store.ScanCustomer(request.Code);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        app.MapPost("/api/terminal/parcel-scan", (ParcelScanRequest request, DemoStore store) =>
        {
            var result = store.ScanParcel(request);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        app.MapPost("/api/orders/{id}/operator-confirm", (string id, DemoStore store) =>
        {
            var result = store.ConfirmByOperator(id);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        app.MapPost("/api/orders/{id}/manual-release", (string id, DemoStore store) =>
        {
            var result = store.ManualRelease(id);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        app.MapPost("/api/orders/{id}/complete", (string id, DemoStore store) =>
        {
            var result = store.Complete(id);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        app.MapPost("/api/orders/{id}/reject", (string id, DemoStore store) =>
        {
            var result = store.Reject(id);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });

        try
        {
            await app.StartAsync();
            _app = app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    public async Task StopAsync()
    {
        if (_app is null) return;
        var app = _app;
        _app = null;
        await app.StopAsync();
        await app.DisposeAsync();
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}
