var builder = DistributedApplication.CreateBuilder(args);

var serviceBus = builder.AddAzureServiceBus("messaging")
    .RunAsEmulator(emulator => emulator
        .WithLifetime(ContainerLifetime.Persistent));

serviceBus.AddServiceBusQueue("orders");

var inventoryService = builder.AddDotnetProject("inventory-api", "../Inventory.Api/Inventory.Api.csproj")
    .WithReference(serviceBus)
    .WaitFor(serviceBus);

builder.AddDotnetProject("gateway-api", "../Gateway.Api/Gateway.Api.csproj")
    .WithReference(inventoryService)
    .WithReference(serviceBus)
    .WaitFor(inventoryService)
    .WaitFor(serviceBus);

builder.Build().Run();
