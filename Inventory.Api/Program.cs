AppContext.SetSwitch("Azure.Experimental.EnableActivitySource", true);
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddAzureServiceBusClient("messaging");
builder.Services.AddHostedService<OrderConsumer>();

var app = builder.Build();

app.MapDefaultEndpoints();

app.MapGet("/stock/{sku}", (string sku) => Results.Ok(new { Sku = sku, Available = 42 }));

app.Run();
