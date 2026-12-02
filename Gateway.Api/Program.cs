using Azure.Messaging.ServiceBus;

AppContext.SetSwitch("Azure.Experimental.EnableActivitySource", true);
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddAzureServiceBusClient("messaging");

builder.Services.AddHttpClient("inventory", client =>
{
    client.BaseAddress = new Uri("https+http://inventory-api");
});

var app = builder.Build();

app.MapDefaultEndpoints();

app.MapGet("/catalog/{sku}", async (string sku, IHttpClientFactory factory) =>
{
    var client = factory.CreateClient("inventory");
    var stock = await client.GetFromJsonAsync<object>($"/stock/{sku}");
    return Results.Ok(new { Source = "Gateway", Data = stock });
});

app.MapPost("/orders", async (string sku, int quantity, ServiceBusClient sbClient) =>
{
    await using var sender = sbClient.CreateSender("orders");
    var payload = System.Text.Json.JsonSerializer.Serialize(new { Sku = sku, Quantity = quantity });
    await sender.SendMessageAsync(new ServiceBusMessage(payload));

    return Results.Accepted(value: new { Status = "OrderQueued", Sku = sku, Quantity = quantity });
});

app.MapPost("/orders/bad", async (ServiceBusClient sbClient) =>
{
    await using var sender = sbClient.CreateSender("orders");

    // Deliberately malformed JSON for exercising dead-letter handling.
    const string payload = "{ \"Sku\": \"BROKEN\", \"Quantity\": }";
    await sender.SendMessageAsync(new ServiceBusMessage(payload)
    {
        ContentType = "application/json"
    });

    return Results.Accepted(value: new { Status = "MalformedOrderQueued" });
});

app.Run();
