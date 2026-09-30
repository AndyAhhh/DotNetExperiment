using Aspire.Hosting;

namespace AspNetAspire.Tests;

public class AdvancedTestingScenarios
{
    [Fact]
    public async Task RemoveAnnotations()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AspNetAspire_AppHost>(cancellationToken);
        // 在Aspire中添加了.WaitFor()或者.WaitForCompletion()等依赖关系，但是某些测试可能不需要等待依赖Resource
        // 则可以在测试中删除WaitAnnotation实现
        foreach (var resource in appHost.Resources)
        {
            var waitAnnotations = resource.Annotations.OfType<WaitAnnotation>().ToList();
            foreach (var annotation in waitAnnotations)
            {
                resource.Annotations.Remove(annotation);
            }
        }
        // 一般场景用于专门测试依赖不可用、启动顺序异常这些故障场景
    }

    [Fact]
    public async Task Override()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AspNetAspire_AppHost>(
            ["AddCache=false"],// 向AppHost传递参数，参数会进入.NET Configuration，可以覆盖appsettings.json中的配置值
            cancellationToken);
        // 修改特定Resource的环境变量
        appHost.CreateResourceBuilder<ProjectResource>("api").WithEnvironment("FeatureFlags__NewCheckout", "true");
        // 可以使用DistributedApplicationFactory在Resource创建之前修改AppHost Configuration，详细请看测试项目类AdvancedTestingScenarios.cs的TestingAspireAppHost类
    }
}