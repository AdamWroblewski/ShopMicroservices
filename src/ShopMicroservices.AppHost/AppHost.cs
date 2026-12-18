var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("shop-postgres-data")
    .WithPgAdmin();

var catalogDb = postgres.AddDatabase("catalogdb");
var orderingDb = postgres.AddDatabase("orderingdb"); 
var paymentDb = postgres.AddDatabase("paymentdb");

var redis = builder.AddRedis("redis");

var rabbitMq = builder.AddRabbitMQ("rabbitmq")
    .WithManagementPlugin();

var catalogApi = builder.AddDotnetProject("catalog-api", "../ShopMicroservices.Catalog.Api/ShopMicroservices.Catalog.Api.csproj")
    .WithReference(catalogDb)
    .WithReference(rabbitMq)
    .WaitFor(catalogDb)
    .WaitFor(rabbitMq);

var basketApi = builder.AddDotnetProject("basket-api", "../ShopMicroservices.Basket.Api/ShopMicroservices.Basket.Api.csproj")
    .WithReference(redis)
    .WithReference(rabbitMq)
    .WaitFor(redis)
    .WaitFor(rabbitMq);

var orderingApi = builder.AddDotnetProject("ordering-api", "../ShopMicroservices.Ordering.Api/ShopMicroservices.Ordering.Api.csproj")
    .WithReference(orderingDb)
    .WithReference(rabbitMq)
    .WaitFor(orderingDb)
    .WaitFor(rabbitMq);

var paymentApi = builder.AddDotnetProject("payment-api", "../ShopMicroservices.Payment.Api/ShopMicroservices.Payment.Api.csproj")
    .WithReference(paymentDb)
    .WithReference(rabbitMq)
    .WaitFor(paymentDb)
    .WaitFor(rabbitMq);

builder.AddDotnetProject("apigw", "../ShopMicroservices.ApiGateway/ShopMicroservices.ApiGateway.csproj")
    .WithReference(catalogApi)
    .WithReference(basketApi)
    .WithReference(orderingApi)
    .WaitFor(catalogApi)
    .WaitFor(basketApi)
    .WaitFor(orderingApi);

builder.Build().Run();