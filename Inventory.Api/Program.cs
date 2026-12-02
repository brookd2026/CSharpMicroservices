using System.Text.Json;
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

app.MapPost("/orders/deadletter/requeue", async (
    OrderRequest order,
    ServiceBusClient client,
    CancellationToken cancellationToken) =>
{
    await using var dlqReceiver = client.CreateReceiver("orders", new ServiceBusReceiverOptions
    {
        SubQueue = SubQueue.DeadLetter,
        ReceiveMode = ServiceBusReceiveMode.PeekLock
    });

    var deadLetterMessage = await dlqReceiver.ReceiveMessageAsync(
        maxWaitTime: TimeSpan.FromSeconds(5),
        cancellationToken);

    if (deadLetterMessage is null)
    {
        return Results.NotFound();
    }

    await using var sender = client.CreateSender("orders");
    var message = new ServiceBusMessage(BinaryData.FromBytes(JsonSerializer.SerializeToUtf8Bytes(order)));
    await sender.SendMessageAsync(message, cancellationToken);
    await dlqReceiver.CompleteMessageAsync(deadLetterMessage, cancellationToken);

    return Results.Ok();
});

app.Run();
