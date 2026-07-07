using DotNetCore.CAP;
using Microsoft.AspNetCore.Mvc;

namespace AspNetCAP.RabbitMQ;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddCap(config =>
        {
            config.UseInMemoryStorage();
            // 使用RabbitMQ作为消息队列时，集成了CAP的消费者在应用启动后会自动创建持久化的队列，后续消息会正常传递到队列中并消费。如果消费者未启动过，则队列不会自动创建，当发布消息时RabbitMQ交换机会丢弃而造成消息丢失
            // 拓展阅读：CAP的设计理念与RabbitMQ思维不一样，它作为事件总线，默认一个应用只定义并使用一个交换机和一个队列，所有消息都通过这个交换机和队列进行传递，CAP会根据消息的路由键来区分不同的消息类型和订阅者，每次从队列中批量获取prefetchCount数量的消息进行消费，在代码中做二次路由（topic模式），每个订阅者都可能是并发执行消费
            config.UseRabbitMQ(options =>
            {
                // 实例地址，默认localhost，配置集群使用逗号分隔，如：192.168.1.111:5672,192.168.1.112:5672
                options.HostName = "localhost";

                // 用户名，默认guest
                options.UserName = "admin";

                // 密码，默认guest
                options.Password = "admin";

                // 虚拟主机，默认/
                options.VirtualHost = "/";

                // Port：端口，默认-1
                options.Port = 5672;

                // ExchangeName：CAP默认交换机名称，默认cap.default.router

                // QueueArguments：队列额外参数x-arguments，默认为不设置

                // 更改已创建队列的选项，下列是默认值
                //options.QueueOptions = new DotNetCore.CAP.RabbitMQOptions.QueueRabbitOptions
                //{
                //    Durable = true,
                //    Exclusive = false,
                //    AutoDelete = false
                //};

                // ConnectionFactoryOptions：RabbitMQClient原生参数

                // 订阅者自定义头信息
                // 当接收非CAP组件发送的消息时，由于CAP需要定义额外的头信息才能正常订阅，所以当缺失时会造成异常，可以手动添加此参数
                //options.CustomHeadersBuilder = (msg, sp) => [
                //    new(DotNetCore.CAP.Messages.Headers.MessageId,sp.GetRequiredService<ISnowflakeId>().NextId().ToString()),
                //    new(DotNetCore.CAP.Messages.Headers.MessageName,msg.RoutingKey)
                //];

                // PublishConfirms：默认值false，是否启用发布确认

                // BasicQosOptions：默认不设定，指定消费的Qos
            });
        });

        builder.Services.AddSingleton<EventSubscriber>();

        var app = builder.Build();

        app.MapGet("/send1", ([FromServices] ICapPublisher capBus) => capBus.PublishAsync("test.rabbitmq.1", DateTimeOffset.Now));

        app.MapGet("/send2", ([FromServices] ICapPublisher capBus) => capBus.PublishAsync("test.rabbitmq.2", "Test content"));

        app.Run();
    }
}

public class EventSubscriber : ICapSubscribe
{
    [CapSubscribe("test.rabbitmq.1")]
    public void ReceiveMessage1(DateTimeOffset time)
    {
        Console.WriteLine("message1 time is:" + time);
    }

    [CapSubscribe("test.rabbitmq.2")]
    public void ReceiveMessage2(string content)
    {
        Console.WriteLine("message2 content is:" + content);
    }
}