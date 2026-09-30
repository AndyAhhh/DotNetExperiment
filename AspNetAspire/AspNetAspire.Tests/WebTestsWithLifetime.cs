using Aspire.Hosting;
using Microsoft.Extensions.Hosting;

namespace AspNetAspire.Tests;

/// <summary>
/// 如果每个测试方法都创建一个AppHost实例，成本比较高
/// 可以让测试类实现IAsyncLifetime，InitializeAsync()：测试开始前创建AppHost，DisposeAsync()：所有测试完成后释放AppHost
/// 关键点在于并没有在测试方法里面CreateAsync()和BuildAsync()，而是在InitializeAsync()中只执行一次，之后每个测试方法都可以访问_app
/// </summary>
public class WebTestsWithLifetime : IAsyncLifetime
{
    private DistributedApplication _app;

    public async ValueTask InitializeAsync()
    {
        var appHost = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.AspNetAspire_Api>(
            // 可以在测试中向AppHost传递参数，参数同时回进入.NET Configuration 系统，因此可以通过命令行参数覆盖配置项
            [
                "--environment=Testing"
            ]);

        _app = await appHost.BuildAsync();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task GetWebResourceRootReturnsOkStatusCode()
    {
        // test code here
    }
}

/// <summary>
/// 通过DistributedApplicationFactory对AppHost的创建过程进行更加细粒度的控制
/// 比如：在Builder之前执行一些代码，Builder之后修改一些配置等
/// 实际DistributedApplicationTestingBuilder内部也使用DistributedApplicationFactory
/// </summary>
public class TestingAspireAppHost() : DistributedApplicationFactory(typeof(Projects.AspNetAspire_Api))// 构造参数传入AppHost项目类型
{
    // override methods here

    // OnBuilderCreating：Builder创建之前
    // 注入配置
    protected override void OnBuilderCreating(
    DistributedApplicationOptions applicationOptions,
    HostApplicationBuilderSettings hostOptions)
    {
        hostOptions.Configuration ??= new();
        hostOptions.Configuration["environment"] = "Development";
        hostOptions.Configuration["AZURE_SUBSCRIPTION_ID"] = "00000000-0000-0000-0000-000000000000";
        hostOptions.Configuration["AZURE_RESOURCE_GROUP"] = "my-resource-group";
    }

    // OnBuilderCreated：Builder已经创建，但是AppHost还未Build
    // 为测试环境中的HttpClient增加标准Resilience
    protected override void OnBuilderCreated(
    DistributedApplicationBuilder applicationBuilder)
    {
        applicationBuilder.Services.ConfigureHttpClientDefaults(clientBuilder =>
        {
            clientBuilder.AddStandardResilienceHandler();
        });
    }
}