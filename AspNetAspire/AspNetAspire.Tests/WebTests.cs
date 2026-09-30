using Aspire.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AspNetAspire.Tests;

public class WebTests
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// 模板自带的测试，提供了一个基础的端到端集成测试，主要用于验证：
    /// 1.AppHost能够成功创建并启动
    /// 2.webfrontend Resource正常运行
    /// 3.向webfrontend发送HTTP请求后，可以得到HTTP 200 OK
    /// </summary>
    [Fact]
    public async Task GetWebResourceRootReturnsOkStatusCode()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;

        // 创建AppHost测试构建器，得到一个IDistributedApplicationTestingBuilder实例，作为整个测试的入口，类似ASP.NET Core中的WebApplicationFactory<T>
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AspNetAspire_AppHost>(cancellationToken);
        // 配置日志，直接操作测试AppHost的IServiceCollection，所有Resource的日志默认重定向到DistributedApplication，因此可以针对Resource日志进行测试和断言
        appHost.Services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Debug);
            // Override the logging filters from the app's configuration
            logging.AddFilter(appHost.Environment.ApplicationName, LogLevel.Debug);
            logging.AddFilter("Aspire.", LogLevel.Debug);
            // To output logs to the xUnit.net ITestOutputHelper, consider adding a package from https://www.nuget.org/packages?q=xunit+logging
        });
        // 配置HTTP Client Resilience
        appHost.Services.ConfigureHttpClientDefaults(clientBuilder =>
        {
            // 给测试环境中的HttpClient添加标准HTTP Resilience Handler
            // 则测试HTTP请求可以使用.NET提供的标准弹性处理能力，例如超时、重试等
            clientBuilder.AddStandardResilienceHandler();
        });

        // 将测试构建器构建为DistributedApplication，之后启动AppHost、创建HttpClient、等待资源健康状态等操作，都通过这个app完成
        await using var app = await appHost.BuildAsync(cancellationToken).WaitAsync(DefaultTimeout, cancellationToken);
        // 启动整个AppHost应用，它会启动AppHost管理的应用资源
        await app.StartAsync(cancellationToken).WaitAsync(DefaultTimeout, cancellationToken);

        // Act：访问 WebFrontend
        // 创建一个针对该Aspire Resource的HttpClient，不需要自己写new HttpClient()，也不需要自己查localhost:xxxx，Aspire知道webfrontend是什么资源，以及它的Endpoint
        var httpClient = app.CreateHttpClient("webfrontend");
        // 等待资源健康，即等待webfrontend进入Healthy状态
        await app.ResourceNotifications.WaitForResourceHealthyAsync("webfrontend", cancellationToken).WaitAsync(DefaultTimeout, cancellationToken);
        // 向webfrontend发送http请求
        var response = await httpClient.GetAsync("/", cancellationToken);

        // Assert：验证结果
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// 测试Aspire Resource的环境变量配置是否正确
    /// 一般用于验证Resource之间的依赖关系
    /// </summary>
    [Fact]
    public async Task WebResourceEnvVarsResolveToApiService()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;

        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AspNetAspire_AppHost>(cancellationToken);

        // 通过Resource名称获取其对应的Resource Builder
        var frontend = builder.CreateResourceBuilder<ProjectResource>("webfrontend");

        // Act
        var executionConfiguration = await ExecutionConfigurationBuilder.Create(frontend.Resource)
            // 在构建Execution Configuration时，把这个Resource的环境变量配置计算出来
            .WithEnvironmentVariablesConfig()
            // 生成该Resource的执行配置
            .BuildAsync(new(DistributedApplicationOperation.Publish), NullLogger.Instance, CancellationToken.None)
            .ConfigureAwait(true);

        // 环境变量集合
        var envVars = executionConfiguration.EnvironmentVariables.ToDictionary();

        // Assert
        Assert.Contains(envVars, static (kvp) =>
        {
            var (key, value) = kvp;

            return key is "APISERVICE_HTTPS"
            //Aspire的绑定表达式，表达为：APISERVICE_HTTPS的值来自apiservice Resource的HTTPS Endpoint URL
                && value is "{apiservice.bindings.https.url}";
        });
    }

    [Fact]
    public async Task Resource_Should_Have_Expected_Annotations()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;

        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AspNetAspire_AppHost>(cancellationToken);

        appHost.Resources.TryGetByName("my-resource", out var resource);

        Assert.NotNull(resource);

        Assert.NotEmpty(resource.Annotations.OfType<ServiceMetricsAnnotation>());

        var metricsConfig = resource.Annotations.OfType<ServiceMetricsAnnotation>().First();

        Assert.True(metricsConfig.Enabled);

        Assert.Equal("/metrics", metricsConfig.MetricsPath);
    }

    // 应用自己的appsettings.json配置不会自动复制到测试项目
    // 官方建议在测试项目中显式配置日志过滤器，例如：
    // builder.Services.AddLogging(logging => logging
    //     .AddFilter("Default", LogLevel.Information)// 保留正常应用日志
    //     .AddFilter("Microsoft.AspNetCore", LogLevel.Warning)// 减少ASP.NET Core基础设施噪声
    //     .AddFilter("Aspire.Hosting.Dcp", LogLevel.Warning));// 减少Aspire/DCP基础设施噪声

    // 不同测试框架对于测试日志的处理方式不同：
    // 1.xUnit
    // 不会自动把普通ILogger日志作为测试输出处理
    // 如果需要日志出现在xUnit的测试输出中，可以使用ITestOutputHelper，常见方案包括：
    // MartinCostello.Logging.XUnit：将ILogger输出到ITestOutputHelper
    // Xunit.DependencyInjection.Logging：与xUnit的依赖注入集成
    // Serilog.Extensions.Logging.File：将日志写入文件
    // Microsoft.Extensions.Logging.Console：输出到Console
    // 2.MSTest
    // Serilog.Extensions.Logging.File
    // Microsoft.Extensions.Logging.Console
    // 3.NUnit
    // Extensions.Logging.NUnit
    // Serilog.Extensions.Logging.File
    // Microsoft.Extensions.Logging.Console
}
