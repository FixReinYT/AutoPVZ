using System.Security.Cryptography;
using System.Text;
using AutoPVZ.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System.Windows;

namespace AutoPVZ.Admin;

public static class Program
{
    [STAThread]
    public static async Task Main()
    {
        var store = new DemoStore();
        var key = Environment.GetEnvironmentVariable("AUTOPVZ_PAIRING_KEY");
        if (string.IsNullOrWhiteSpace(key))
            key = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://0.0.0.0:5080");
        builder.Services.AddSingleton(store);
        var api = builder.Build();

        api.Use(async (context, next) =>
        {
            if (context.Request.Path.Equals("/api/health", StringComparison.OrdinalIgnoreCase))
            {
                await next();
                return;
            }

            var supplied = context.Request.Headers["X-AutoPVZ-Key"].ToString();
            var expectedBytes = Encoding.UTF8.GetBytes(key);
            var suppliedBytes = Encoding.UTF8.GetBytes(supplied);
            if (!CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new ApiMessage(false, "Неверный ключ подключения."));
                return;
            }

            await next();
        });

        api.MapGet("/api/health", () => Results.Ok(new { status = "online", app = "AutoPVZ Admin" }));
        api.MapGet("/api/orders", (DemoStore s) => Results.Ok(s.GetOrders()));
        api.MapGet("/api/events", (DemoStore s) => Results.Ok(s.GetEvents()));
        api.MapGet("/api/orders/{id}", (string id, DemoStore s) =>
        {
            IResult result;
            var order = s.GetOrder(id);
            if (order is null) result = Results.NotFound();
            else result = Results.Ok(order);
            return result;
        });
        api.MapPost("/api/orders", (CreateOrderRequest request, DemoStore s) =>
        {
            var result = s.Create(request);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        api.MapPost("/api/terminal/customer-scan", (ScanRequest request, DemoStore s) =>
        {
            var result = s.ScanCustomer(request.Code);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        api.MapPost("/api/terminal/parcel-scan", (ParcelScanRequest request, DemoStore s) =>
        {
            var result = s.ScanParcel(request);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        api.MapPost("/api/orders/{id}/operator-confirm", (string id, DemoStore s) =>
        {
            var result = s.ConfirmByOperator(id);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        api.MapPost("/api/orders/{id}/manual-release", (string id, DemoStore s) =>
        {
            var result = s.ManualRelease(id);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        api.MapPost("/api/orders/{id}/complete", (string id, DemoStore s) =>
        {
            var result = s.Complete(id);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });
        api.MapPost("/api/orders/{id}/reject", (string id, DemoStore s) =>
        {
            var result = s.Reject(id);
            return Results.Json(result, statusCode: result.Ok ? 200 : 400);
        });

        try
        {
            await api.StartAsync();
            var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            application.Run(new AdminWindow(store, key));
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Не удалось запустить AutoPVZ Server на порту 5080. Возможно, порт уже занят.\n\n" + ex.Message,
                "AutoPVZ Admin",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            try { await api.StopAsync(); } catch { /* Server may not have started. */ }
            await api.DisposeAsync();
        }
    }
}
