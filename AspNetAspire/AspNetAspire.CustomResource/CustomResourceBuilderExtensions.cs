using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;

namespace AspNetAspire.CustomResource;

// 为资源提供一个添加的扩展方法
public static class CustomResourceBuilderExtensions
{
    public static IResourceBuilder<CustomResource> AddCustom(this IDistributedApplicationBuilder builder,
        [ResourceName] string name,// [ResourceName]特性可以让IDE工具和Aspire对Resource Name提供验证和检查
        int? httpPort = null,
        int? smtpPort = null,
        IResourceBuilder<ParameterResource>? token = null)
    {
        var tokenParameter = token?.Resource ??
            ParameterResourceBuilderExtensions.CreateDefaultPasswordParameter(builder, $"{name}-token");

        var resource = new CustomResource(name, tokenParameter);

        // Inline Event Subscription
        builder.Eventing.Subscribe<ResourceReadyEvent>(
            resource,
            (@event, cancellationToken) =>
            {
                var logger = @event.Services.GetRequiredService<ResourceLoggerService>().GetLogger(resource);

                return Task.CompletedTask;
            });

        return builder.AddResource(resource)
            .WithImage("library/redis")// 镜像路径/镜像名
            .WithImageRegistry("docker.io")// 镜像注册中心
            .WithImageTag("latest")// 镜像版本
            .WithImagePullPolicy(ImagePullPolicy.Default)// 镜像拉取策略
            .WithHttpEndpoint(targetPort: 1080, port: httpPort, name: "http")
            .WithEndpoint(targetPort: 1025, port: smtpPort, name: "smtp")
            .WithEnvironment(context =>
            {
                context.EnvironmentVariables["user"] = "root";
            });
    }
}