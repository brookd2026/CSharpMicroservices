using Azure.Messaging.ServiceBus;

AppContext.SetSwitch("Azure.Experimental.EnableActivitySource", true);
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddAzureServiceBusClient("messaging");
builder.Services.AddHostedService<OrderConsumer>();

var app = builder.Build();

app.MapDefaultEndpoints();

app.MapGet("/stock/{sku}", (string sku) => Results.Ok(new { Sku = sku, Available = 42 }));

app.MapGet("/orders/deadletter", async (ServiceBusClient client) =>
{
    await using var dlqReceiver = client.CreateReceiver("orders", new ServiceBusReceiverOptions
    {
        SubQueue = SubQueue.DeadLetter
    });

    var messages = await dlqReceiver.PeekMessagesAsync(maxMessages: 10);

    var results = messages.Select(m => new
    {
        m.MessageId,
        m.DeadLetterReason,
        m.DeadLetterErrorDescription,
        Body = m.Body.ToString(),
        m.EnqueuedTime
    });

    return Results.Ok(results);
});

app.Run();
