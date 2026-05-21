using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace DotNetOpenTelemetry.Web;

public partial class OrderTelemetry
{
    private static readonly ActivitySource _activitySource = new(nameof(OrderService));
    private readonly ILogger<OrderTelemetry> _logger;

    public Counter<long> OrderCount { get; }

    public OrderTelemetry(IMeterFactory meterFactory, ILogger<OrderTelemetry> logger)
    {
        var meter = meterFactory.Create(nameof(OrderService));
        OrderCount = meter.CreateCounter<long>("orders_created_total");
        _logger = logger;
    }

    public Activity? StartCreateOrderActivity(string userId, decimal amount)
    {
        var activity = _activitySource.StartActivity("CreateOrder");
        activity?.SetTag("user.id", userId);
        activity?.SetTag("order.amount", amount);

        return activity;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Order created by user {UserId} with amount {Amount}")]
    public partial void LogOrderCreated(string userId, decimal amount);
}