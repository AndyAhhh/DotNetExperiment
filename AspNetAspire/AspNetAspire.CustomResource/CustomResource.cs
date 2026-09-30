using Aspire.Hosting.ApplicationModel;

namespace AspNetAspire.CustomResource;

/// <summary>
/// 自定义容器资源
/// </summary>
public sealed class CustomResource(string name, ParameterResource token)
    : ContainerResource(name), IResourceWithConnectionString
{
    private readonly ParameterResource _token = token;

    public EndpointReference Endpoint => new(this, "smtp");

    // ReferenceExpression表示一个延迟解析的引用表达式
    // 最终可以得到类似以下的Connection String
    // Endpoint=http://localhost:8086;
    // Token=xxxxx
    public ReferenceExpression ConnectionStringExpression =>
        ReferenceExpression.Create($"Endpoint={Endpoint.Property(EndpointProperty.Url)};" +
            $"Token={_token}");
}