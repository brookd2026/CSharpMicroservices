using System.Text.Json;
using Azure.Messaging.ServiceBus;

public sealed record OrderRequest(string Sku, int Quantity);

public class OrderConsumer(ServiceBusClient client, ILogger<OrderConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var processor = client.CreateProcessor("orders");

        processor.ProcessMessageAsync += async args =>
        {
            var body = args.Message.Body.ToString();

            try
            {
                var order = JsonSerializer.Deserialize<OrderRequest>(
                    body,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (order is null || string.IsNullOrWhiteSpace(order.Sku) || order.Quantity <= 0)
                {
                    logger.LogWarning("Invalid order request received: {Body}", body);
                    await args.DeadLetterMessageAsync(
                        args.Message,
                        "InvalidOrderRequest",
                        "The order payload did not contain a valid SKU and quantity.",
                        stoppingToken);
                    return;
                }

                logger.LogInformation(
                    "Inventory received order for {Sku}, quantity {Quantity}",
                    order.Sku,
                    order.Quantity);

                await args.CompleteMessageAsync(args.Message, stoppingToken);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Malformed order JSON received");

                await args.DeadLetterMessageAsync(
                    args.Message,
                    "InvalidPayload",
                    ex.Message,
                    stoppingToken);
            }
        };

        processor.ProcessErrorAsync += args =>
        {
            logger.LogError(args.Exception, "Service Bus processing error");
            return Task.CompletedTask;
        };

        await processor.StartProcessingAsync(stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
