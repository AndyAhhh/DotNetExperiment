namespace DotNetOpenTelemetry.Web;

/// <summary>
/// 模拟在DI中订单服务模块的Telemetry记录
/// </summary>
public class OrderService(OrderTelemetry orderTelemetry)
{
    private readonly OrderTelemetry _orderTelemetry = orderTelemetry;

    public async Task CreateOrderAsync(string userId, decimal amount)
    {
        using var activity = _orderTelemetry.StartCreateOrderActivity(userId, amount);

        // mock order creation logic
        await Task.Delay(TimeSpan.FromSeconds(2));
        // mock end

        _orderTelemetry.OrderCount.Add(1);

        _orderTelemetry.LogOrderCreated(userId, amount);
    }
}