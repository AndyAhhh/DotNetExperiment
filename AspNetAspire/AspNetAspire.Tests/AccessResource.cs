namespace AspNetAspire.Tests;

public class AccessResource
{
    [Fact]
    public async Task AccessResources()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AspNetAspire_AppHost>(cancellationToken);
        await using var app = await appHost.BuildAsync(cancellationToken);

        // DistributedApplication和DistributedApplicationFactory都提供了CreateHttpClient()方法
        // 根据AppHost中的Resource名称创建对应Resource的HttpClient
        // 测试代码不需要知道api实际使用的端口，Aspire回根据Resource名称找到对应的Endpoint，并创建正确的HttpClient
        var client = app.CreateHttpClient(
            "api",
            "https"// 如果Resource有多个Endpoint，可以通过endpointName参数指定具体使用哪个Endpoint，不指定则使用默认Endpoint
        );
        var response = await client.GetAsync("/", cancellationToken);

        // 获取Resource提供的连接信息
        // 例如获取postgres的连接字符串，检查数据库状态
        var connectionString = await app.GetConnectionStringAsync("postgres", cancellationToken);
        // await using var connection = new NpgsqlConnection(connectionString);
        // await connection.OpenAsync();
        // var command = new NpgsqlCommand("SELECT COUNT(*) FROM users", connection);
        // var count = await command.ExecuteScalarAsync();

        // 等待Resource达到指定状态，注意Runnig不等于Ready
        await app.ResourceNotifications.WaitForResourceAsync("webfrontend", KnownResourceStates.Running, cancellationToken);
        // 如果Resource配置了Health Check，可以使用WaitForResourceHealthyAsync()
        await app.ResourceNotifications.WaitForResourceHealthyAsync("webfrontend", cancellationToken);

        // 如果Resource启动失败，Resource进入Exited或者FailedToStart时，对应的stdout/stderr日志已经可以在测试环境中的Host Logs中获取
        await app.ResourceNotifications.WaitForResourceAsync("some-resource", KnownResourceStates.Exited, cancellationToken);

        // 除了访问Resource外，还可以主动控制Resource的生命周期
        // 例如AppHost中使用了.WithExplicitStart()控制Resource默认不会自动启动，测试可以通过ExecuteCommandAsync()执行Resource Command手动启动
        await app.ResourceCommands.ExecuteCommandAsync("webfrontend", KnownResourceCommands.StartCommand, cancellationToken); // KnownResourceCommands.StopCommand则表示停止

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}