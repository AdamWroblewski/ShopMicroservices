using System.Text.Json;
using MassTransit;
using Microsoft.Extensions.Caching.Distributed;
using ShopMicroservices.Contracts;
using ShopMicroservices.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var redisConnection = builder.Configuration.GetConnectionString("redis");
if (!string.IsNullOrWhiteSpace(redisConnection))
{
    builder.AddRedisDistributedCache("redis");
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddMassTransit(x =>
{
    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitConnection = builder.Configuration.GetConnectionString("rabbitmq");
        if (!string.IsNullOrWhiteSpace(rabbitConnection))
        {
            cfg.Host(new Uri(rabbitConnection));
        }
        else
        {
            cfg.Host("localhost", "/", h =>
            {
                h.Username("guest");
                h.Password("guest");
            });
        }

        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();

app.MapDefaultEndpoints();

static string GetBasketKey(string customerId) => $"basket:{customerId}";

var group = app.MapGroup("/api/basket").WithTags("Basket");

group.MapGet("/{customerId}", async (string customerId, IDistributedCache cache, CancellationToken ct) =>
{
    var json = await cache.GetStringAsync(GetBasketKey(customerId), ct);
    var items = string.IsNullOrEmpty(json)
        ? new List<BasketItemContract>()
        : JsonSerializer.Deserialize<List<BasketItemContract>>(json) ?? new List<BasketItemContract>();

    var total = items.Sum(i => i.UnitPrice * i.Quantity);
    return Results.Ok(new CustomerBasketDto(customerId, items, total));
});

group.MapPost("/{customerId}/items", async (
    string customerId,
    AddBasketItemRequest request,
    IDistributedCache cache,
    CancellationToken ct) =>
{
    var key = GetBasketKey(customerId);
    var json = await cache.GetStringAsync(key, ct);
    var items = string.IsNullOrEmpty(json)
        ? new List<BasketItemContract>()
        : JsonSerializer.Deserialize<List<BasketItemContract>>(json) ?? new List<BasketItemContract>();

    var existing = items.FirstOrDefault(i => i.ProductId == request.ProductId);
    if (existing is not null)
    {
        items.Remove(existing);
        items.Add(existing with { Quantity = existing.Quantity + request.Quantity });
    }
    else
    {
        items.Add(new BasketItemContract(request.ProductId, request.ProductName, request.UnitPrice, request.Quantity));
    }

    await cache.SetStringAsync(key, JsonSerializer.Serialize(items), ct);

    var total = items.Sum(i => i.UnitPrice * i.Quantity);
    return Results.Ok(new CustomerBasketDto(customerId, items, total));
});

group.MapPost("/{customerId}/checkout", async (
    string customerId,
    IDistributedCache cache,
    IPublishEndpoint publishEndpoint,
    CancellationToken ct) =>
{
    var key = GetBasketKey(customerId);
    var json = await cache.GetStringAsync(key, ct);
    var items = string.IsNullOrEmpty(json)
        ? new List<BasketItemContract>()
        : JsonSerializer.Deserialize<List<BasketItemContract>>(json) ?? new List<BasketItemContract>();

    if (items.Count == 0)
    {
        return Results.BadRequest(new { Message = "Basket is empty." });
    }

    var checkoutId = Guid.NewGuid();
    var totalAmount = items.Sum(i => i.UnitPrice * i.Quantity);

    await publishEndpoint.Publish(new CheckoutStarted(
        CheckoutId: checkoutId,
        CustomerId: customerId,
        Items: items,
        TotalAmount: totalAmount,
        CreatedAtUtc: DateTime.UtcNow), ct);

    await cache.RemoveAsync(key, ct);

    return Results.Accepted($"/api/orders/{checkoutId}", new
    {
        CheckoutId = checkoutId,
        CustomerId = customerId,
        TotalAmount = totalAmount,
        Status = "CheckoutStarted"
    });
});

app.Run();

public record AddBasketItemRequest(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity);
public record CustomerBasketDto(string CustomerId, List<BasketItemContract> Items, decimal TotalAmount);