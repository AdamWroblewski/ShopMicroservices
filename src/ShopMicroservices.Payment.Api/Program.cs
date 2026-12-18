using MassTransit;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopMicroservices.Payment.Api.Messaging.Consumers;
using ShopMicroservices.Payment.Api.Persistence;
using ShopMicroservices.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

var paymentConnectionString = builder.Configuration.GetConnectionString("paymentdb")
    ?? "Host=localhost;Port=5432;Database=paymentdb;Username=postgres;Password=postgres";

var dataSourceBuilder = new NpgsqlDataSourceBuilder(paymentConnectionString);
var paymentDataSource = dataSourceBuilder.Build();

builder.Services.AddDbContext<PaymentDbContext>(options =>
    options.UseNpgsql(paymentDataSource));

builder.AddServiceDefaults();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<ProcessPaymentConsumer>();

    x.AddEntityFrameworkOutbox<PaymentDbContext>(o =>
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

using var scope = app.Services.CreateScope();
var paymentDb = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
await paymentDb.Database.EnsureCreatedAsync();

app.MapDefaultEndpoints();
app.UseHttpsRedirection();

app.Run();