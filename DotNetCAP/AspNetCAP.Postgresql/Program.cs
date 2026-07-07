using DotNetCore.CAP;
using DotNetCore.CAP.PostgreSql;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Savorboard.CAP.InMemoryMessageQueue;

namespace AspNetCAP.Postgresql;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddCap(config =>
        {
            config.UseInMemoryMessageQueue();
            // UseEntityFramework<XXXDbContext>(); //使用EFCore存储消息表
            config.UsePostgreSql(options =>
            {
                // 连接字符串，无需填写数据库名称，CAP会自动创建一个默认的数据库
                options.ConnectionString = "Server=127.0.0.1;Port=5432;User Id=postgres;Password=postgres;";

                // Schema：默认cap
                options.Schema = "cap";

                // DataSource：NpgsqlDataSource
            });
        });

        builder.Services.AddSingleton<EventSubscriber>();
        //builder.Services.AddSingleton<IStorageInitializer, MyTableInitializer>();

        var app = builder.Build();

        app.MapGet("/send", ([FromServices] ICapPublisher capBus) =>
        {
            // 发送后published表会记录一个发送数据
            capBus.PublishAsync("test.storage", "This is the message.");

            // 可以结合事务使用，以下为伪代码，保证业务的数据库操作和CAP消息推送在同一事务中（失败时，CAP插入published表操作也会回滚，即取消发送）：
            // ADO.NET
            // using (var connection = new Npgsql.NpgsqlConnection("ConnectionString"))
            // {
            //     using (var transaction = connection.BeginTransaction(capBus, autoCommit: false))
            //     {
            //         //your business code
            //         connection.Execute("insert into test(name) values('test')", 
            //             transaction: (IDbTransaction)transaction.DbTransaction);
            //         capBus.Publish("sample.rabbitmq.mysql", DateTime.Now);
            //         transaction.Commit();
            //     }
            // }

            // EfCore
            // using (var trans = dbContext.Database.BeginTransaction(capBus, autoCommit: false))
            // {
            //     dbContext.Persons.Add(new Person() { Name = "ef.transaction" });
            //     capBus.Publish("sample.rabbitmq.mysql", DateTime.Now);
            //     dbContext.SaveChanges();
            //     trans.Commit();
            // }
        });

        app.Run();
    }
}

public class EventSubscriber : ICapSubscribe
{
    // 接收后received表会记录一个接收数据
    [CapSubscribe("test.storage")]
    public void Handle(string message)
    {
        Console.WriteLine($"Received message: {message}");
    }
}

/// <summary>
/// 自定义表名称
/// 重写IStorageInitializer接口获取表名称
/// </summary>
public class MyTableInitializer : PostgreSqlStorageInitializer
{
    public MyTableInitializer(ILogger<PostgreSqlStorageInitializer> logger, IOptions<PostgreSqlOptions> options, IOptions<CapOptions> capOptions) : base(logger, options, capOptions)
    {
    }

    public override string GetPublishedTableName()
    {
        //你的 发送消息表 名称
        throw new NotImplementedException();
    }

    public override string GetReceivedTableName()
    {
        //你的 接收消息表 名称
        throw new NotImplementedException();
    }
}