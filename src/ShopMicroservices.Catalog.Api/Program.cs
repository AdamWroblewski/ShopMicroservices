using MassTransit;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopMicroservices.Catalog.Api.Domain;
using ShopMicroservices.Catalog.Api.Messaging.Consumers;
using ShopMicroservices.Catalog.Api.Persistance;
using ShopMicroservices.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

var catalogConnectionString = builder.Configuration.GetConnectionString("catalogdb")
    ?? "Host=localhost;Port=5432;Database=catalogdb;Username=postgres;Password=postgres";

var dataSourceBuilder = new NpgsqlDataSourceBuilder(catalogConnectionString);
dataSourceBuilder.EnableDynamicJson();
var catalogDataSource = dataSourceBuilder.Build();

builder.Services.AddDbContext<CatalogDbContext>(options =>
    options.UseNpgsql(catalogDataSource));

builder.AddServiceDefaults();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<ReserveStockConsumer>();
    x.AddConsumer<ReleaseStockConsumer>();

    x.AddEntityFrameworkOutbox<CatalogDbContext>(o =>
    {
        o.UsePostgres();
        o.UseBusOutbox();
    });

    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitConnection = builder.Configuration.GetConnectionString("rabbitmq");
        if (!string.IsNullOrWhiteSpace(rabbitConnection))
        {
            cfg.Host(new Uri(rabbitConnection));
        }

        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();

app.MapDefaultEndpoints();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    await dbContext.Database.EnsureCreatedAsync();

    if (!await dbContext.Products.AnyAsync())
    {
        dbContext.Products.AddRange(
            new Product
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Name = "Klawiatura mechaniczna",
                Price = 399.00m,
                StockQuantity = 15
            },
            new Product
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Name = "Mysz bezprzewodowa",
                Price = 249.00m,
                StockQuantity = 30
            },
            new Product
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                Name = "Monitor 27 cali QHD",
                Price = 1499.00m,
                StockQuantity = 8
            });

        await dbContext.SaveChangesAsync();
    }
}

var group = app.MapGroup("/api/catalog").WithTags("Catalog");

group.MapGet("/products", async (CatalogDbContext dbContext, CancellationToken ct) =>
{
    var items = await dbContext.Products
        .AsNoTracking()
        .Select(p => new ProductDto(p.Id, p.Name, p.Price, p.StockQuantity))
        .ToListAsync(ct);

    return Results.Ok(items);
});

group.MapGet("/products/{id:guid}", async (Guid id, CatalogDbContext dbContext, CancellationToken ct) =>
{
    var product = await dbContext.Products
        .AsNoTracking()
        .Where(p => p.Id == id)
        .Select(p => new ProductDto(p.Id, p.Name, p.Price, p.StockQuantity))
        .FirstOrDefaultAsync(ct);

    return product is null ? Results.NotFound() : Results.Ok(product);
});

app.Run();

public record ProductDto(Guid Id, string Name, decimal Price, int Stock);