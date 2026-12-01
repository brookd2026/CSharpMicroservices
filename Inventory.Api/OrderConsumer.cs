using Azure.Messaging.ServiceBus;

public class OrderConsumer(ServiceBusClient client, ILogger<OrderConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var processor = client.CreateProcessor("orders");

        processor.ProcessMessageAsync += async args =>
        {
            var body = args.Message.Body.ToString();
            logger.LogInformation("Inventory received order event: {OrderPayload}", body);
            await args.CompleteMessageAsync(args.Message, stoppingToken);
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
