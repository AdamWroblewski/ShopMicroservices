using MassTransit;
using Microsoft.EntityFrameworkCore;
using ShopMicroservices.Ordering.Api;
using ShopMicroservices.Ordering.Api.Persistence;
using ShopMicroservices.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddNpgsqlDbContext<OrderingDbContext>("orderingdb");

builder.Services.AddMassTransit(x =>
{
    x.AddSagaStateMachine<OrderCheckoutSaga, OrderCheckoutState>()
        .EntityFrameworkRepository(r =>
        {
            r.ExistingDbContext<OrderingDbContext>();
            r.UsePostgres();
        });

    x.AddEntityFrameworkOutbox<OrderingDbContext>(o =>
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

app.MapDefaultEndpoints();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
    await dbContext.Database.EnsureCreatedAsync();
}

app.MapGet("/api/orders/{checkoutId:guid}", async (Guid checkoutId, OrderingDbContext dbContext, CancellationToken ct) =>
{
    var state = await dbContext.OrderCheckoutStates
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.CorrelationId == checkoutId, ct);

    return state is null
        ? Results.NotFound()
        : Results.Ok(new
        {
            state.CorrelationId,
            state.CurrentState,
            state.CustomerId,
            state.TotalAmount,
            state.PaymentTransactionId,
            state.FailureReason,
            state.CreatedAtUtc,
            state.UpdatedAtUtc
        });
});

app.Run();