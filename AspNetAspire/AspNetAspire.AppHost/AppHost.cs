// Doc version：13.5.3

// 在Aspire引用时需加IsAspireProjectResource="false", 以标注此类库非服务类
using Aspire.Hosting.Docker;
using Aspire.Hosting.Eventing;
using Aspire.Hosting.Kubernetes;
using Aspire.Hosting.Kubernetes.Resources;
using Aspire.Hosting.Lifecycle;
using Aspire.Hosting.Publishing;
using AspNetAspire.CustomResource;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

// Foundations
// Model your app - Overview and concepts - Glossary
{
    // Core concepts：
    // AppHost：分布式应用程序架构的编排项目
    // Resource：编排的构建块，类型有Projects、Containers、Executables、Cloud services、Parameters
    // Distributed application：AppHost编排后生成的应用
    // Service defaults：第三方.NET项目加入aspire的预配置类库，第三方.NET项目通过builder.AddServiceDefaults()注入默认服务
    // Polyglot：aspire是一个跨语言平台组件

    // APIs and patterns：
    // WithReference()：用于组织连接多个Resource，1.将连接相关信息注入到环境变量；2.设置服务发现；3.在项目中按顺序启动
    // WaitFor()：等待资源可用后再执行启动
    // WaitForCompletion()：等待资源完成或结束后再执行启动
    // WaitForStart()：等待资源启动后再执行启动

    // Key terms：
    // Connection string：连接字符串，会在AppHost中通过资源依赖引用时自动注入环境变量，如：Host=localhost;Port=5432;Database=mydb;Username=postgres;Password=secret
    // Service discovery：服务发现，在资源依赖引用时通过DNS/环境变量相互解析，如：http://apiservice
    // Health check：健康检查，用于aspire检查应用是否处于可用状态，默认通过/health和/alive路由
    // Environment variable：环境变量，aspire通过环境变量去配置各个服务：Connection strings: ConnectionStrings__resourcename、Service endpoints: services__servicename__https__0、或者通过WithEnvironment()自定义

    // Resource types：
    // Hosting integration：用于AppHost主机集成的资源，如：Aspire.Hosting.PostgreSQL的AddPostgres("db")
    // Client integration：用于客户端集成的资源，如：Aspire.Npgsql的builder.AddNpgsqlDataSource("db")

    // Execution modes：
    // Run mode：本地运行模式，执行aspire run或者直接运行AppHost项目
    // Publish mode：生成部署清单模式，执行aspire publish，aspire会生成Docker Compose、Kubernetes、Helm等部署清单文件，供部署使用

    // Dashboard and observability：
    // Aspire dashboard：aspire提供的可视化操作面板
    // OpenTelemetry：aspire提供的可观测性集成，支持OpenTelemetry协议，aspire会自动收集应用程序的指标、日志和追踪信息，并将其发送到OpenTelemetry Collector或其他兼容的后端系统

    // Common patterns：
    // Emulator pattern：模拟器模式，用于在本地开发和测试环境中模拟第三方服务的行为
    // Existing resource pattern：现有资源模式，用于在aspire中集成已有的资源，如数据库、消息队列等

    // API reference terms：
    // Terms：
    // IResourceAnnotation：用于标注资源的接口，aspire会根据标注的接口类型进行资源的管理和操作
    // WithAnnotation：用于为资源添加标注，aspire会根据标注的类型进行资源的管理和操作
    // ReferenceExpression：用于在资源之间建立引用关系，aspire会根据引用关系进行资源的管理和操作
    // ResourceNotificationService：用于资源通知的服务，aspire会根据资源的状态变化发送通知
    // Concepts：
    // DAG：有向无环图，aspire会根据资源之间的依赖关系构建DAG，以确保资源的启动顺序和依赖关系正确
    // Heterogeneous DAG： 异构有向无环图，aspire支持不同类型的资源之间的依赖关系，如服务、容器、数据库等
    // Publisher：发布器，aspire支持将应用程序发布到不同的目标环境，如Docker Compose、Kubernetes、Helm等
    // Hoisting：提升，aspire支持将资源的配置和依赖关系提升到更高的层级，以便在不同的环境中共享和复用
    // Deferred evaluation：延迟求值，aspire支持在运行时动态计算资源的配置和依赖关系，以便在不同的环境中进行自适应调整
    // Lifecycle events：生命周期事件，aspire支持在资源的生命周期中触发特定的事件，如启动、停止、更新等  
}

var builder = DistributedApplication.CreateBuilder(args);

// Model your app - Service & networking - Service discovery
{
    // 增加一个.NET服务资源
    var resource1 = builder.AddDotnetProject("resource1", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj");

    // 通过WithReference()建立依赖关系，resource2可以通过https+http://resource1访问resource1
    var resource2 = builder.AddDotnetProject("resource2", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithReference(resource1);

    // 命名Endpoint，有些服务可能有多个Endpoint，aspire支持为其命名，请求格式为scheme://_endpointName.serviceName
    // 如https+http://_dashboard.resource1表示访问resource1的dashboard Endpoint，而https+http://resource1表示访问resource1的默认Endpoint
    // （Endpoint与Port不同，它表示一个服务可以被访问的网络入口，而Port表示具体的端口号；例如一个API：https://localhost:5001，这里就代表一个完整的Endpoint，其中Scheme：https，Host：localhost，Port：5001）
    // 1.可通过AppHost的配置文件指定服务的端口
    // 当访问https://resource解析至https://10.2.3.4:8080；当访问https://_dashboard.resource1解析至https://10.2.3.4:9999
    // {
    //   "Services": {
    //     "resource1": {
    //       "https": "https://10.2.3.4:8080",
    //       "dashboard": "https://10.2.3.4:9999"
    //     }
    //   }
    // }
    // 2.可通过在Aspire中增加Endpoint（原应用的Endpoint仍然有效）
    resource2.WithHttpsEndpoint(port: 9999, name: "dashboard");
    // 3.可通过Kubernetes的DNS SRV指定服务的Endpoint（当aspire应用部署到Kubernetes时，可以使用DNS SRV解析服务）
    // apiVersion: v1
    // kind: Service
    // metadata:
    //   name: basket
    // spec:
    //   selector:
    // name: basket - service
    //   clusterIP: None
    //   ports:
    //     -name: default
    //       port: 8080
    //     - name: dashboard
    //       port: 9999
    // Kubernetes会为这两个Endpoint创建DNS SRV记录
    // 要让.NET应用能够通过DNS SRV解析服务，需要配置：
    // builder.Services.AddServiceDiscoveryCore();
    // builder.Services.AddDnsSrvServiceEndpointProvider();
    // 在Node.js中则使用const records = await resolveSrv( '_default._tcp.basket' );

    // 在aspire中：
    // https+http://resource1意为先用https，失败再使用http
    // https://_dashboard.resource1意为访问resource1的dashboard Enpoint
}

// Model your app - Service & networking - Environment variables
{
    // 使用WithReference()引用一个提供连接字符串的资源后，aspire会自动生成环境变量，格式：ConnectionStrings__{resource-name}，资源名称会原样保留，包括大小写
    var redis = builder.AddRedis("redis");
    var project = builder.AddDotnetProject("project", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithReference(redis);// project资源会获得环境变量：ConnectionStrings__redis，内容为redis的连接字符串，在project中可以通过Configuration读取

    // 使用WithReference()引用一个提供Endpoint的资源后，aspire会为每个Endpoint生成环境变量，格式：{RESOURCE_NAME}_{ENDPOINT_NAME}（名称会经过编码）
    var projectMain = builder.AddDotnetProject("project-main", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj");
    var projectSub = builder.AddDotnetProject("project-sub", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithReference(projectMain);// projectSub资源会获取环境变量：PROJECT_MAIN_HTTP和PROJECT_MAIN_HTTPS（后缀来自Endpoint名称，不一定是URI Scheme）

    // aspire会自动为.NET服务生成环境变量，格式：services__{resource-name}__{endpoint-key}__{index}，资源名称会原样保留，包括大小写
    var resource = builder.AddDotnetProject("Resource", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj");// 如果该项目拥有HTTP Endpoint，则会生成环境变量：services__Resource__http__0

    // 资源可以将其属性（Resource Property）暴露为环境变量，格式：{RESOURCE_NAME}_{PROPERTY}（名称会经过编码），例如一个名为my-clickhouse的ClickHouse资源可能会暴露环境变量：MY_CLICKHOUSE_HOST、MY_CLICKHOUSE_PORT、MY_CLICKHOUSE_USER、MY_CLICKHOUSE_PASSWORD等

    // 环境变量资源名称编码规则：
    // 当资源名称被用于Endpoint URL或Resource Property环境变量时，Aspire会进行以下转换：
    // 1.不是ASCII字母、数字或下划线的字符，都会被替换为_
    // 2.如果名称以数字开头，则添加前导下划线
    // 3.转为大写
    // （ConnectionStrings__类型的环境变量不会对资源名称进行编码，资源名称会被原样保留，包括连字符和大小写）

    // 自定义环境变量
    resource.WithEnvironment("HOST", "localhost");

    // 在Aspire dashboard中可查看实际注入到每个资源中的环境变量
}

// Model your app - Service & networking - Networking overview
{
    var project = builder.AddDotnetProject("project", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj");

    // Networking overview内循环网络使aspire的应用能够在开发环境中互相通信

    // 对于Proxy Endpoint的资源，aspire会自动启动一个Proxy，并为其分配监听端口。Proxy会将请求转发到应用实际监听的端口（这两个端口可以不同）
    project.WithEndpoint(name: "tcp", isProxied: true);
    project.WithEndpoint(name: "tcp", port: 8080, isProxied: true);// 指定服务对外端口

    // 对于Proxyless Endpoint的资源，则不会经过aspire的Proxy管理，需要直接连接资源的Enpoint（需要指定targetPort告知aspire实际监听资源的端口）
    project.WithEndpoint(name: "tcp", isProxied: false, targetPort: 8080);

    // 对于Container资源，aspire会创建专用Network，使容器在本地开发过程中能够发现其他容器并与其他容器通信。当AppHost进程结束后，Network也会被清理
    // 如果存在Container资源使用Persistent Lifetime，那么Network也是Persistent的，除非手动删除，否则不会被清理
    // Network命名规则：Session Network：aspire-session-network-<unique-id>-<app-host-name>；Persistent Network：aspire-persistent-network-<project-hash>-<app-host-name>
    // 默认情况下，Container资源使用资源名称作为DNS别名
    builder.AddContainer("mydb", "image");// 其他Container可以通过mydb:{port}访问
    builder.AddContainer("mydb", "image").WithContainerNetworkAlias("db").WithContainerNetworkAlias("db2");// 其他Container可以通过mydb:{port}、db:{port}和db2:{port}访问

    // 假设服务有多个Replica，则浏览器只需要访问Proxy Endpoint，Proxy会自动把负载进行分发

    // 实现IResourceWithEndpoints的资源都可以使用WithEndpoint()方法，当被WithReference()时，会将资源的所有Endpoint提供给引用它的Resource（可使用ExcludeReferenceEndpoint排除，但仍可以显式引用它）
    project.WithEndpoint("tcp", ep => ep.ExcludeReferenceEndpoint = true); // 排除引用时的Endpoint
    var resource = builder.AddDotnetProject("resource", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithReference(project.GetEndpoint("tcp"));// 但是resource仍然可以显式引用
}

// Model your app - Service & networking - Container networking
{
    // 容器->容器之间的通信可以通过Bridge Network实现
    // 容器->Host上的服务通信则无法实现，需要aspire通过Developer Control Plane（DCP）解决
    // 工作流程如下：
    // 1.当AppHost构建时，DCP会识别哪些Container引用了Host上带有Endpoint的资源，则需要建立Tunnel
    // 2.DCP会在Bridge Network中部署Tunnel Container，为每一个需要访问的Host Port提供一个单独的Port，Container访问的则是DCP提供的Tunnel Port
    // 3.DCP会将Tunnel Container地址和对应的映射Port提供给Container，通过Reference Expressions注入，可能是环境变量、启动参数等
    // 4.Host停止时，DCP会清理Tunnel Container

    // aspire使用Network Identifiers（网络标识符）实现上下文相关的Endpoint解析，同一个Endpoint，根据调用方所在的网络环境不同，可以解析成不同的地址
    // KnownNetworkIdentifiers提供了一些预定义的Network Identifiers
    // 1.LocalhostNetwork：Endpoint从Host主机上访问，例如：localhost:5000
    // 2.DefaultAspireContainerNetwork：Endpoint从Container Bridge Network内部访问
    // 3.PublicInternet：Endpoint从外部网络/公共Internet访问
    var project = builder.AddDotnetProject("project", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj");
    project.GetEndpoint("http", KnownNetworkIdentifiers.LocalhostNetwork);// 指定Network Context去获取Endpoint（通常无需直接使用，在调用WithReference()时，aspire会自动根据resource所在的网络环境选择正确的Endpoint）

    // 禁用Container Tunnel
    // 1.通过环境变量关闭：ASPIRE_ENABLE_CONTAINER_TUNNEL=false
    // 2.launchSettings.json中禁用：{ "profiles": { "https": { "commandName": "Project", "environmentVariables": { "ASPIRE_ENABLE_CONTAINER_TUNNEL": "false" } } } }
}

// Model your app - Configuration - External parameters
{
    // Parameter表示应用运行时需要从外部获取的一个值
    // 值可来自于（按照优先级获取）：
    // 1.环境变量，例如Parameters__*
    // 2.配置文件，例如appsettings.json、secret.json等，默认从Parameters节点获取
    // 3.如果都没有配置，则由Aspire在运行/发布时要求用户输入
    var username = builder.AddParameter("custom-username").AsOptional();// 创建名为custom-username的参数资源，并是可选的
    var password = builder.AddParameter("custom-password", secret: true).AsRequired();// 创建名为custom-password的参数资源，并标记为secret参数，Aspire会在Dashboard中隐藏其值，并是必须的
    var project = builder.AddDotnetProject("project", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithEnvironment("ENV_USERNAME", username);// 把custom-username参数传给project并成为应用的环境变量
    username.Resource.TryGetCurrentValue(out _);// 读取当前参数值，而不会触发交互式输入提示
    password.WithDescription("", enableMarkdown: true);// 给参数增加说明，并指定是否使用markdown格式
    password.WithCustomInput(p => new()
    {
        InputType = InputType.Text,
        Name = "",
    });// 定制Dashboard中参数输入控件

    var customConfig = builder.AddParameterFromConfiguration("custom-config-password", "CustomConfig:Database:Password");// 指定配置结构去获取

    var connectionString = builder.AddConnectionString("mysql");// 配置链接字符串，默认从配置文件ConnectionStrings中获取
    var connectionString2 = builder.AddConnectionString("mysql2", ReferenceExpression.Create($"Endpoint=https://api.contoso.com/v1;Key={username}"));// 配置链接字符串，从代码生成，示例由多个Parameter组合

    project.WaitFor(connectionString);// 当前资源需要等待被引用的资源准备好

    // parameters示例，运行模式使用redis资源组件，否则（发布模式）使用配置文件的生产环境redis实例
    var redis = builder.ExecutionContext.IsRunMode ?
        builder.AddRedis("redis") :
        builder.AddConnectionString("redis");
}

// Model your app - Observability - Health checks
{
    // .NET服务调用builder.AddServiceDefaults();之后，Develop环境默认会提供两个健康检查api：GET /health和GET /alive
    // /health表示应用是否正常运行，并且已经准备好接收请求。当其通过后aspire才会将其认定为ready即可用状态
    // /alive表示应用进程是否仍然正常运行。可能会出现/health->Unhealthy，/alive->Healthy的情况，表示应用进程仍然在运行，但应用无法正常提供完整服务

    // 用于非Develop环境可增加如下措施：
    // 1.Health check Timeout（防止大量Health Check请求长期占用资源）
    // builder.Services.AddRequestTimeouts(
    //     configure: static timeouts =>
    //         timeouts.AddPolicy("HealthChecks", TimeSpan.FromSeconds(5)));
    // 2.Health check Output cache（避免大量请求不断执行实际Health Check）
    // builder.Services.AddOutputCache(
    //     configureOptions: static caching =>
    //         caching.AddPolicy("HealthChecks",
    //         build: static policy => policy.Expire(TimeSpan.FromSeconds(10))));
    // 3.应用Health策略：app.MapGroup("").CacheOutput("HealthChecks").WithRequestTimeout("HealthChecks");

    // aspire的集成资源如PostgreSQL等，默认已经带上Health check，可用通过以下方式禁用：
    // 1.通过配置关闭
    // {
    //     "Aspire": {
    //         "Npgsql": {
    //             "DisableHealthChecks": true
    //         }
    //     }
    // }
    // 2.代码关闭
    // builder.AddNpgsqlDbContext<MyDbContext>(
    // "postgresdb",
    // static settings => settings.DisableHealthChecks = true);

    // AppHost Resource Health Checks
    // 与/health和/alive不同，它是AppHost用于判断资源是否Ready，用于启动服务的先后顺序
    // 通过在AppHost指定.WithHttpHealthCheck("/health");后，aspire根据这个/health判断资源是否ready，当依赖资源WaitFor()它时，则会等待它的/health返回200后才会继续启动
}

// Model your app - Observability - Telemetry
{
    // .NET服务调用builder.AddServiceDefaults();之后，即会为应用配置OpenTelemetry的Logging、Tracing和Metrics，以及配置相应的exporter
    // aspire使用OTLP（OpenTelemetry Protocol）作为标准的数据传输方式，对应用进行Telemetry收集
    // OpenTelemetry定义了一系列环境变量用于控制服务相关配置，比如：
    // 1.OTEL_SERVICE_NAME=myfrontend，表示当前服务名称是myfrontend
    // 2.OTEL_RESOURCE_ATTRIBUTES=service.instance.id=1a5f9c1e-e5ba-451b-95ee-ced1ee89c168，用于指定service.instance.id
    // 3.OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4318，表示Telemetry发送到目标的OTLP Endpoint
    // aspire会自动设置这些环境变量，dashboard本身实现了一个OTLP Server负责接收Telemetry，在本地开发中，这些数据会暂存内存中

    // 当DEBUG启动Aspire时：
    // 1.启动Aspire dashboard以及DCP（Developer Control Plane，负责控制和管理Aspire AppHost中定义的资源）
    // 2.Aspire自动向.NET服务添加OpenTelemetry所需的环境变量
    // 3.Resources启动，DCP启动AppHost中配置的资源
    // 4.应用的Telemetry数据会发送到Aspire Dashboard
    // 5.在Aspire Dashboard中可以查看应用的Telemetry数据，包括日志、指标和追踪信息

    // 可以调整Export配置，比如OTEL_BSP_SCHEDULE_DELAY、OTEL_BLRP_SCHEDULE_DELAY、OTEL_METRIC_EXPORT_INTERVAL等，调整收集频率

    // Telemetry还支持通过AI Agent访问

    // Aspire CLI提供了用于获取Telemetry的命令，例如：
    // 1.aspire otel logs，获取Logs
    // 2.aspire otel traces，获取Traces
    // 3.aspire describe，查看Resource状态
    // 4.aspire otel spans，查询span
    // 5.--format Json，用于返回结构化文本
    // 6.aspire export，把Telemetry和Resource打包为.zip文件

    // Aspire Dashboard还可以通过MCP暴露Dashboard数据

    // Aspire Dashboard还提供HTTP API：/api/telemetry/返回OTLP JSON
}

// Model your app - Data & storage - Persist data with volumes
{
    // Volume由容器运行时创建和管理
    builder.AddRedis("redis1").WithVolume("", "", ""); // 为Resource Container配置Volume，参数name：Volume名称，target：Container中需要持久化的数据目录，env：通过环境变量暴露volume的实际存储路径，isReadOnly：是否只读（默认false）
    builder.AddRedis("redis2").WithDataVolume(); // 为Resource Container配置Volume，自动创建适合该Resource的Volume，数据卷命名规则：{appHostProjectName}-{resourceName}-data

    // Bind Mount则是把文件或目录直接挂载到Container中
    builder.AddRedis("redis3").WithBindMount("", "");// 为Resource Container配置Bind Mount，参数source：主机需要挂载的目录，target：容器的目标目录，isReadOnly：是否只读（默认false）
    builder.AddRedis("redis4").WithDataBindMount("");// 与WithDataVolume()类似，为Resource Container配置Bind Mount，自动使用适合该Resource的Bind Mount
}

// Model your app - Data & storage - Resource annotations
{
    // 资源注解是一个实现了IResourceAnnotation的接口对象，用于提供额外的Metadata、Configuration和Behavior
    // 一个Resource可以有多个Annotation，aspire中不同的组件都可以读取这些Annotation
    builder.AddDotnetProject("project", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithUrl("admin", "http://localhost:8080/admin");// Dashboard根据对应的Annotation显示一个管理页面链接

    // Deployment Tools，部署工具通过读取Annotation，生成部署所需的基础设施配置

    // Hosting Layer，Hosting层可以根据Annotation决定Resource在运行时应该如何配置

    // Testing Infrastructure，测试系统读取Annotation，从而检查Resource是否按照预期进行了配置

    // .WithCommand(...)会向Resource添加ResourceCommandAnnotation；.WithUrl(...)会向Resource添加ResourceUrlAnnotation，其他组件则可以读取这些Annotation执行相应行为
    var resource = builder.AddDotnetProject("resource", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithCommand("", "", async context => new ExecuteCommandResult { Success = true })
        .WithUrl("");

    // 直接使用.WithAnnotation()添加Annotation，其中behavior参数控制当存在相同类型的Annotation会如何处理：
    // ResourceAnnotationMutationBehavior.Append：保留已存在的相同Annotation类型并追加当前Annotation
    // ResourceAnnotationMutationBehavior.Replace：替代已存在的相同Annotation类型

    resource.Resource.Annotations.OfType<EndpointAnnotation>();// 获取Annotations，从当前Resource的所有Annotation中筛选出EndpointAnnotation
    resource.Resource.TryGetLastAnnotation<EndpointAnnotation>(out var endpoint);// 获取最后添加的指定类型Annotation

    // 常见Annotation类型：
    // EndpointAnnotation：定义Resource的网络Endpoint，比如.WithEndpoint()
    // ResourceUrlAnnotation：定义显示在Aspire Dashboard中的自定义URL，比如应用的管理界面，比如.WithUrl()
    // EnvironmentCallbackAnnotation：根据其他Resource状态，在运行时修改环境变量，比如.WithReference(database)，内部会使用EnvironmentCallbackAnnotation生成对应的环境变量配置
    // ContainerMountAnnotation：定义Container Resource的Volume Mount，比如.WithDataVolume()
    // HealthCheckAnnotation：将Health Check与Resource关联起来，比如.WithHttpHealthCheck("/health")
    // WaitAnnotation：声明一个Resource依赖另一个Resource，并控制启动顺序（等待Resource变成 Healthy，而不仅仅是启动），包含.WaitFor()、.WaitForStart()、.WaitForHealthy()和.WaitForCompletion()
    // ReplicaAnnotation：指定一个Resource应该运行多少个实例，比如.WithReplicas();
    // PersistenceAnnotation：控制Resource的生命周期持久化策略，比如.WithPersistentLifetime()，即使AppHost重启，该Resource也存在
    // ExplicitStartupAnnotation：阻止Resource自动启动，比如.WithExplicitStart()，在Aspire启动时不会自动启动，需要在Aspire Dashboard中手动启动

    // 自定义Annotation（主要用途是将Resource特有的Metadata和Behavior保存到App Model中，然后让其他Aspire组件使用这些信息）
    resource.WithMetrics();// 具体类定义看文档结尾处
    // Annotation还能用于测试Resource配置是否正确，具体看测试类Resource_Should_Have_Expected_Annotations()
}

// AppHost - Configuration - Overview
{
    // AppHost是Aspire中负责定义、配置并启动整个分布式应用的项目，其配置主要通过Launch Profile（启动配置文件）提供
    // AppHost有两种形式：
    // 1.Project-based AppHost：使用dotnet new aspire-apphost创建，Launch Profile位于Properties/launchSettings.json
    // 2.File-based AppHost：使用aspire new创建，Launch Profile位于apphost.run.json（aspire.config.json只负责指定AppHost的入口文件）
    // 常用配置：
    // ASPIRE_ALLOW_UNSECURED_TRANSPORT：是否允许使用HTTP而不是HTTPS，默认false
    // ASPIRE_CONTAINER_RUNTIME：指定容器运行时，默认docker（目前支持docker和podman）
    // ASPIRE_DCP_USE_DEVELOPER_CERTIFICATE：是否使用ASP.NET Core Developer Certificate保护内部DCP，默认true
    // ASPIRE_ENVIRONMENT：设置AppHost Environment，默认null（指定Development、Production等，只影响AppHost）
    // ASPIRE_VERSION_CHECK_DISABLED：是否关闭Aspire版本检查，默认false
    // 资源服务配置：
    // ASPIRE_RESOURCE_SERVICE_ENDPOINT_URL：用于配置AppHost Resource Service的地址，Launch Profile会随机生成一个，默认null
    // ASPIRE_DASHBOARD_RESOURCESERVICE_APIKEY：Resource Service使用API Key对请求进行身份验证，默认Aspire会自动生成一个128bit entropy的Token
    // Dashboard 配置（Aspire默认自动启动Dashboard）：
    // ASPNETCORE_URLS：配置Dashboard的访问地址，如果没有允许非安全传输即ASPIRE_ALLOW_UNSECURED_TRANSPORT=false，则必须使用https而不能使用http，默认null（在launchSettings.json中，这个地址来自于applicationUrl）
    // ASPNETCORE_ENVIRONMENT：设置Dashboard的运行环境，默认Production
    // ASPIRE_DASHBOARD_OTLP_ENDPOINT_URL：配置Dashboard接收OTLP Telemetry的gRPC地址，Aspire会将这个地址配置到Resource的OTEL_EXPORTER_OTLP_ENDPOINT，并且将资源配置为OTEL_EXPORTER_OTLP_PROTOCOL=grpc
    // ASPIRE_DASHBOARD_OTLP_HTTP_ENDPOINT_URL：同上，除gRPC外还可使用HTTP
    // ASPIRE_DASHBOARD_CORS_ALLOWED_ORIGINS：用于需要跨域访问Dashboard API的场景，默认Dashboard会根据Resource Endpoint自动计算允许的Origin，可使用此配置覆盖默认行为，默认null
    // ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS：Dashboard是否允许匿名访问，默认false
    // ASPIRE_DASHBOARD_FRONTEND_BROWSERTOKEN：Dashboard的BrowserToken，如果没有指定则Aspire会自动生成一个具有128-bit entropy的Browser Token
    // ASPIRE_DASHBOARD_TELEMETRY_OPTOUT：Dashboard是否发送usage telemetry，默认false
    // ASPIRE_DASHBOARD_API_ENABLED：是否启用Dashboard Telemetry API，默认true（AppHost始终会将这个配置设置为true）
    // ASPIRE_DASHBOARD_FORWARDEDHEADERS_ENABLED：是否启用Forwarded Headers Middleware，会使用X-Forwarded-Proto、X-Forwarded-Host分别替换Request Context中的Scheme、Host，在反向代理时帮助Dashboard正确判断用户的请求信息，默认false
    // 内部配置（一般不是提供给开发者直接配置）：
    // AppHost:Directory：表示AppHost所在项目的目录，可以通过IDistributedApplicationBuilder.AppHostDirectory访问，如果没有则使用Content Root
    // AppHost:Path：表示 AppHost的路径，Directory + Application Name组合得到
    // AppHost:Sha256：当前Application的Hash，在Publish Mode下，基于AppHost名称生成，否则基于AppHost Path生成，让Aspire能够识别当前机器上的AppHost
    // AppHost:OtlpApiKey：用于Dashboard OTLP Service的认证，默认情况自动生成128-bit entropy token
    // AppHost:DashboardApiKey：访问Dashboard Telemetry API的API Key（如果AppHost:McpApiKey没有设置，它会作为MCP authentication的fallback）
    // AppHost:BrowserToken：用于AppHost启动的Dashboard的Browser Token（可以通过ASPIRE_DASHBOARD_FRONTEND_BROWSERTOKEN设置）
    // AppHost:ResourceService:AuthMode：决定访问Resource Service时使用什么认证方式，默认ApiKey（如果ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true，则变为Unsecured）
    // AppHost:ResourceService:ApiKey：Resource Service使用的API Key（可以通过ASPIRE_DASHBOARD_RESOURCESERVICE_APIKEY设置）
    // 高级编排属性（一般不是提供给开发者直接配置）：
    // DcpCliPath：指定DCP可执行文件的位置，一般情况无需开发者指定（工作方式，使用Aspire SDK时Build System会完成：1.引入平台对应的Aspire.Hosting.Orchestration的Nuget包，2.把DcpCliPath设置到包中，3.路径会在AppHost编译后嵌入到Assembly Metadata）
    // 三种方式覆盖DCP路径：
    // 1.MSBuild Property：<DcpCliPath>C:\path\to\dcp.exe</DcpCliPath>
    // 2.命令行参数：--dcp-cli-path /path/to/dcp
    // 3.Configuration：DcpPublisher:CliPath
    // 什么时候需要覆盖DcpCliPath：Aspire开发者、CI/CD环境中、Troubleshooting即排查Aspire问题时用于确认是否由DCP版本造成的
}

// AppHost - Configuration - Certificate configuration
{
    // Aspire提供两套互相配合的证书API（只有Run Mode下生效，解决本地开发环境的证书问题）
    // 1.HTTPS Endpoint APIs：服务端证书，配置Resource提供HTTPS服务时使用的证书
    // 2.Certificate Trust APIs：客户端证书，配置Resource访问其他HTTPS应该信任的证书
    // 通常在生产环境中正常使用CA签发的证书，在本地开发环境则使用自签名证书（Self-signed Certificate），但是自签名证书默认并不受浏览器和应用程序的信任
    // 在aspire run命令中，Aspire CLI会自动确保Development Certificate已创建和被系统信任，一般情况无需手动操作，也可显式执行aspire certs trust用于信任开发证书（如果证书状态出现异常，可执行aspire certs clean清理旧证书，再执行aspire certs trust重新建立证书）

    // 在Linux下Aspire会将开发证书导出到~/.aspnet/dev-certs/trust，但是使用OpenSSL的应用程序未必会自动发现这个目录，因此需要让SSL_CERT_DIR包含这个目录
    // 例如在~/.bashrc、~/.zshrc、~/.profile中加入：
    // if [ -z "$SSL_CERT_DIR" ]; then
    //     export SSL_CERT_DIR="/usr/lib/ssl/certs:$HOME/.aspnet/dev-certs/trust"
    // else
    //     export SSL_CERT_DIR="$SSL_CERT_DIR:$HOME/.aspnet/dev-certs/trust"
    // fi
    // 这里的/usr/lib/ssl/certs需要根据Linux发行版确认，常见目录还包括/etc/ssl/certs、/etc/pki/tls/certs，修改之后重新加载Shell Profile，或者重新打开Terminal

    // DCP负责Aspire本地开发环境中的资源编排，也需要TLS进行安全通信
    // Aspire优先使用ASP.NET Core Development Certificate来保护内部DCP Server，如果找不到则自动回退到DCP自己生成的临时证书（可以通过ASPIRE_DCP_USE_DEVELOPER_CERTIFICATE配置控制）

    // 1.HTTPS Endpoint配置
    // 对于支持WithHttpsCertificateConfiguration()的Resource，Aspire会尝试自动配置证书（一些常见的Resource已支持，如YARP、Redis、Keycloak等）
    // 如果希望显式指定Resource使用ASP.NET Core Development Certificate，可以使用.WithHttpsDeveloperCertificate()（只在Run Mode下生效）
#pragma warning disable ASPIRECERTIFICATES001
    var certPassword = builder.AddParameter("cert-password", secret: true);
    var resource1 = builder.AddDotnetProject("resource1", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithHttpsDeveloperCertificate(certPassword);// 如果证书私钥经过加密，还可以提供密码参数
    // 如果不想使用Development Certificate，也可以使用自己的X.509 Certificate
    var certificate = new System.Security.Cryptography.X509Certificates.X509Certificate2("path/to/certificate.pfx", "password");// 加载自己的证书
    resource1.WithHttpsCertificate(certificate, certPassword);// 将证书用于HTTPS Endpoint，同样可以提供密码参数
    // 无需Aspire自动部署HTTPS证书
    resource1.WithoutHttpsCertificate();
    // 自定义证书逻辑，提供的并非证书而是证书的信息回调：
    // CertificatePath：PEM格式Certificate的路径
    // KeyPath：PEM格式Private Key的路径
    // PfxPath：PFX/PKCS#12格式证书的路径
    // Password：Private Key的密码（如果已配置）
    // Arguments：Resource的命令行参数列表
    // EnvironmentVariables：Resource的环境变量
    // ExecutionContext：当前执行上下文
    // Resource：当前配置的Resource
    resource1.WithHttpsCertificateConfiguration(ctx =>
    {
        // 通过命令行参数传递Certificate
        ctx.Arguments.Add("--tls-cert");
        ctx.Arguments.Add(ctx.CertificatePath);
        ctx.Arguments.Add("--tls-key");
        ctx.Arguments.Add(ctx.KeyPath);
        // 或者通过环境变量传递
        ctx.EnvironmentVariables["TLS_CERT_FILE"] = ctx.CertificatePath;
        ctx.EnvironmentVariables["TLS_KEY_FILE"] = ctx.KeyPath;
        // 如果Resource使用PFX
        ctx.EnvironmentVariables["TLS_PFX_FILE"] = ctx.PfxPath;
        // 如果私钥有密码
        if (ctx.Password is not null)
        {
            ctx.EnvironmentVariables["TLS_KEY_PASSWORD"] = ctx.Password;
        }
        return Task.CompletedTask;
    });
#pragma warning restore ASPIRECERTIFICATES001

    // 2.Certificate Trust配置
    // 默认情况下，Aspire会让Resource信任Development Certificate
    var redis = builder.AddRedis("redis");
    redis.WithDeveloperCertificateTrust(true);// 显式设置Resource是否信任Development Certificate
    // 如果需要使用自己的CA，可以创建一个Certificate Authority Collection，相当于一个CA Bundle，里面包含多个Certificate
    var certificates = new System.Security.Cryptography.X509Certificates.X509Certificate2Collection();
    certificates.ImportFromPemFile("path/to/certificate.pem");// 加载自定义证书
    var certBundle = builder.AddCertificateAuthorityCollection("my-bundle").WithCertificates(certificates);// 创建CA Collection
    redis.WithCertificateAuthorityCollection(certBundle);// 给Resource使用
    // 当配置自定义证书时，还可设置证书与Resource的默认Trust Store如何组合
    // 1.Append：在默认信任证书基础上增加自定义证书
    // 2.Override：完全替换默认信任证书，只信任配置的证书
    // 3.System：使用系统Root CA+自定义证书，覆盖默认配置
    // 4.None：不进行任何自定义Certificate Trust，完全依赖自己默认的Certificate Trust行为
    redis.WithCertificateTrustScope(CertificateTrustScope.Append);
    // （Python本身不支持原生地向默认Trust Store追加证书，因此Python的Append模式只能应用OTEL Trust配置）
    // 自定义信任逻辑
    // Scope：Resource的CertificateTrustScope
    // Arguments：Resource命令行参数
    // EnvironmentVariables：用于配置Certificate Trust的环境变量（默认情况下可能包含SSL_CERT_DIR，如果使用Override/System还可能包含SSL_CERT_FILE）
    // CertificateBundlePath：指向自定义Certificate Bundle的路径Provider
    // CertificateDirectoriesPath：指向包含单独Certificate文件的目录路径Provider
    redis.WithCertificateTrustConfiguration(ctx =>
    {
        // 添加命令行参数
        ctx.Arguments.Add("--use-system-ca");
        // 自定义环境变量
        ctx.EnvironmentVariables["MY_CUSTOM_CERT_VAR"] = ctx.CertificateBundlePath;
        ctx.EnvironmentVariables["CERTS_DIR"] = ctx.CertificateDirectoriesPath;
        return Task.CompletedTask;
    });
    // Aspire已经为Node.js、Python、Container类Resource提供默认实现，使用标准OpenSSL配置方式
    // 如果Resource是Container，可以指定Certificate在Container内部存放的位置（若WithContainerCertificatePaths多次调用，只有最后一次生效）
    redis.WithContainerCertificatePaths(
        customCertificatesDestination: "/custom/certs/path",// customCertificatesDestination：自定义Certificate文件在Container中存放的基础目录
        defaultCertificateBundlePaths: ["/etc/ssl/certs/ca-certificates.crt"],// defaultCertificateBundlePaths：Container中默认CA Bundle的位置，如果CertificateTrustScope是Override/System，Aspire会额外将Custom Certificate Bundle写入这些路径
        defaultCertificateDirectoryPaths: ["/etc/ssl/certs"]);// defaultCertificateDirectoryPaths：Container中单独Certificate文件所在的目录，如果CertificateTrustScope是Append，Aspire会把这些目录与上传的Certificate Artifact路径组合起来
}

// AppHost - Container registry configuration
{
    // Aspire支持显式的容器镜像仓库配置
#pragma warning disable ASPIRECOMPUTE003
    // 对于兼容Docker的注册中心，使用以下方法增加
    var dockerHubRegistry = builder.AddContainerRegistry("dockerhub", "docker.io");// Docker Hub
    var GitHubRegistry = builder.AddContainerRegistry("ghcr", "ghcr.io");// Git Hub
    // 建议使用Parameter代替硬编码
    var registryEndpoint = builder.AddParameter("registry-endpoint");
    var registryRepository = builder.AddParameter("registry-repository");
    var registry = builder.AddContainerRegistry("private-registry", registryEndpoint, registryRepository);// 可定义私有注册中心，只要兼容Docker Registry API即可
    // 部署时，AspNetAspire_Api的容器镜像会被推送到注册中心
    builder.AddDotnetProject("resource1", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithContainerRegistry(dockerHubRegistry);

    // 注册中心通常不允许匿名Push，而身份认证信息应该由部署环境提供而非AppHost（部署环境提前做好docker login...身份认证）
    // 在CI/CD中通过其Secret系统管理用户密码，如以下YAML：
    // - name: Login to GitHub Container Registry
    //   uses: docker/login-action@v3
    //   with:
    //     registry: ghcr.io
    //     username: ${{ github.actor }}
    //     password: ${{ secrets.GITHUB_TOKEN }}
    // - name: Push images
    //   run: aspire do push
    // 对于Azure注册中心ACR（Azure Container Registry），Aspire提供了专用集成
    var environment = builder.AddAzureContainerAppEnvironment("myenv");
    builder.AddDotnetProject("resource2", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithContainerRegistry(environment);
    // ACR已存在，无需Aspire再创建一个新的
    var registryName = builder.AddParameter("registryName");
    var rgName = builder.AddParameter("rgName");
    var acr = builder.AddAzureContainerRegistry("my-acr").PublishAsExisting(registryName, rgName); //告诉Aspire这个ACR已经存在，部署时使用现有资源，而非新建一个ACR
    builder.AddAzureContainerAppEnvironment("env").WithAzureContainerRegistry(acr);
    builder.AddDotnetProject("resource3", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithContainerRegistry(acr);
#pragma warning restore ASPIRECOMPUTE003
    // 使用命令aspire do push，Aspire会分别构建所有Compute Resource的镜像，生成对应的Tag，把镜像推送到配置好的注册中心，示例结果如下（Pipeline实际上把Build和Push拆成不同步骤）：
    // 16:03:38 (pipeline-execution) → Starting pipeline-execution...
    // 16:03:38 (build-api) → Starting build-api...
    // 16:03:43 (push-api) → Starting push-api...
    // 16:03:43 (push-api) → Pushing api to container-registry
    // 16:03:44 (push-api) i [INF] Docker tag for api -> docker.io/username/api:latest succeeded.
    // 16:04:05 (push-api) i [INF] Docker push for docker.io/username/api:latest succeeded.
    // 16:04:05 (push-api) ✓ Successfully pushed api to docker.io/username/api:latest (21.3s)
    // 16:04:05 (push-api) ✓ push-api completed successfully
    // 使用命令aspire do build则只会构建镜像，不会执行Push
    // 使用命令aspire do deploy，则会包含Build->Push->Deploy
}

// AppHost - Hot Reload and watch
{
    // Aspire中存在两个层次的watch行为
    // 1.AppHost Watch：监视AppHost本身，当其应用模型发生变化时，Aspire会重新启动整个应用拓扑
    // 启用Watch后，Aspire会负责监控AppHost的文件变化（AppHost.cs/apphost.mts），当检测到变化时会重新启动应用拓扑，使修改生效
    // 当使用aspire run或aspire start启动Aspire时，默认不会自动监视AppHost或Resource源代码文件
    // 需要启动defaultWatchEnabled：aspire config set features.defaultWatchEnabled true
    // 本地全局应用：aspire config set features.defaultWatchEnabled true --global
    // 查看当前配置：aspire config list --all
    // 2.Resource Watch/Hot Reload：针对具体Resource，取决于Resource的框架或运行时是否支持Hot Reload、Watch、Restart或Rebuild
    // 如果资源不支持Hot Reload，可以使用aspire resource控制单个Resource重新构建
    // 停止：aspire resource <resource-name> stop
    // 启动：aspire resource <resource-name> start
    // Rebuild单个C#资源：aspire resource <resource-name> rebuild
    // 对于C#资源，可以直接使用.NET SDK提供的dotnet watch：dotnet watch --project './src/MyApp.AppHost/MyApp.AppHost.csproj'
    // 除了Aspire CLI外，某些IDE本身也提供Hot Reload喝Debugging，如：Visual Studio、Visual Studio Code（安装Aspire扩展）、JetBrains Rider
    // 当通过Debugger运行AppHost时，Aspire会把Hot Reload行为交给IDE，因此IDE Hot Reload与Aspire CLI Watch是两套机制
}

// AppHost - Eventing
{
    // 通过事件机制在AppHost的不同生命周期订阅事件，按照生命周期发生的顺序，主要包括：
    // 1.BeforeStartEvent：AppHost启动之前触发
    // 2.ResourceEndpointsAllocatedEvent：某个Resource的Endpoint分配完成之后触发
    // 3.AfterResourcesCreatedEvent：Resource创建完成之后触发
    // C#示例如下：
    // 使用Build API，包括OnBeforeStart（AppHost启动之前）、OnBeforePublish（开始发布Manifest之前）、OnAfterPublish（Manifest发布完成之后）
    builder.OnBeforeStart(static (@event, cancellationToken) =>
    {
        var logger = @event.Services.GetRequiredService<ILogger<Program>>();
        logger.LogInformation("BeforeStartEvent");
        return Task.CompletedTask;
    });
    // 使用Eventing API，包括BeforeStartEvent（AppHost启动之前）、BeforePublishEvent（开始发布Manifest之前）、AfterPublishEvent（Manifest发布完成之后）
    builder.Eventing.Subscribe<AfterResourcesCreatedEvent>(
    static (@event, cancellationToken) =>
    {
        var logger = @event.Services.GetRequiredService<ILogger<Program>>();
        logger.LogInformation("AfterResourcesCreatedEvent");
        return Task.CompletedTask;
    });

    // 通过事件机制在Resource的不同生命周期订阅事件，按照生命周期发生的顺序，主要包括：
    // 1.InitializeResourceEvent：Orchestrator通知Resource开始初始化
    // 2.ResourceEndpointsAllocatedEvent：Orchestrator已经为Resource分配Endpoint
    // 3.ConnectionStringAvailableEvent：Resource的Connection String已经可以使用
    // 4.BeforeResourceStartedEvent：Resource即将启动
    // 5.ResourceReadyEvent：Resource第一次进入Ready状态
    // 6.ResourceStoppedEvent：Resource停止后
    // C#示例如下：
    // 包括：OnInitializeResource()、OnResourceEndpointsAllocated()、OnConnectionStringAvailable()、OnBeforeResourceStarted()、OnResourceReady()、OnResourceStopped()
    var cache = builder.AddRedis("cache");
    cache.OnInitializeResource(
    static (resource, @event, cancellationToken) =>
    {
        var logger = @event.Services.GetRequiredService<ILogger<Program>>();
        logger.LogInformation("1. OnInitializeResource");
        return Task.CompletedTask;
    });

    // 有些Event会阻塞后续执行，如果在Event里执行一个非常耗时的操作，那么Resource的启动也可能会被延迟
    // 一个事件到底是否阻塞，取决于事件发布时使用的EventDispatchBehavior

    // 创建自定义事件
    // AppHost全局事件使用：IDistributedApplicationEvent
    // Resource事件使用：IDistributedApplicationResourceEvent
    // 定义之后，通过PublishAsync<T>(T, CancellationToken)/PublishAsync<T>(T,EventDispatchBehavior,CancellationToken)发布
    // 其中EventDispatchBehavior参数指定分发模式，即多个Handler的执行方式：
    // 1.BlockingSequential（默认）：顺序执行，阻塞
    // 2.BlockingConcurrent：并发执行，阻塞
    // 3.NonBlockingSequential：顺序执行，非阻塞
    // 4.NonBlockingConcurrent：并发执行，非阻塞

    // 封装事件订阅
    builder.Services.AddEventingSubscriber<LifecycleLoggerSubscriber>();// 或者TryAddEventingSubscriber()
}

// AppHost - Resource types - Resource lifetimes
{
    // Aspire中的Resource支持多种生命周期模式
    // 1.Session（默认）：跟随AppHost，会话结束就清理；使用.WithSessionLifetime()
    // 2.Persistent：AppHost停止后继续存在（当启用aspire watch并检测到Resource配置变化后仍然会执行重建），不支持Replicas，AppHost停止后Aspire proxy endpoint就无法使用；使用.WithPersistentLifetime()
    // 3.Parent-process：跨AppHost重启，但跟随指定父进程清理；使用.WithParentProcessLifetime(processId)
    // 4.Resource-scoped：跟随另一个Resource的生命周期；使用.WithLifetimeOf(resource)
    // 其中还有一个独立概念：WithExplicitStart()，它不是生命周期类型，而是控制Resource是否随着AppHost自动启动
#pragma warning disable ASPIREPERSISTENCE001
    var cache = builder.AddRedis("cache").WithSessionLifetime();// 这是默认行为，.WithSessionLifetime()可以省略
    // 指定Persistent声明周期和容器名称后
    // 1.当容器不存在时Aspire会执行创建并管理；
    // 2.当容器存在且由Aspire创建，则会执行管理，如配置发生变化自动重新创建；
    // 3.当容器存在但不是Aspire创建，则不会执行管理
    cache.WithPersistentLifetime().WithContainerName("my-shared-postgres");
#pragma warning restore ASPIREPERSISTENCE001
}

// AppHost - Resource types - Dockerfiles
{
    // 指定Aspire启动时构建Dockerfile的两种方式：
    // 1.AddDockerfile()：使用Dockerfile创建一个新的Container Resource
    // 2.WithDockerfile()：给一个已存在的Container Resource指定自定义Dockerfile
    // 两者都要求Dockerfile已经存在，并不会创建Dockerfile文件
    // （如果需要AppHost代码生成Dockerfile，使用AddDockerfileBuilder()、WithDockerfileBuilder()或AddDockerfileFactory()、WithDockerfileFactory()）
    var container = builder.AddDockerfile("mycontainer", "relative/context/path");
    var redis = builder.AddRedis("redis").WithDockerfile("../redis");// 已经提供了资源，但是不使用默认的Redis镜像，而是自定义镜像
    builder.AddDockerfile("mycontainer", "relative/context/path", "Dockerfile.debug");// 默认Aspire会寻找目录的Dockerfile文件，也可以使用dockerfilePath指定Dockerfile
    // 实际场景中可以根据Run/Publish模式选择Dockerfile
    var myContainer = builder.ExecutionContext.IsRunMode
        ? builder.AddDockerfile(
              "mycontainer", "relative/context/path", "Dockerfile.debug")
        : builder.AddDockerfile(
              "mycontainer", "relative/context/path", "Dockerfile.release");
    // 优先使用.WithDockerfile(),这样Aspire可以知道具体资源类型，并使用资源的相关接口，如：builder.AddPostgres("postgres").WithDockerfile("../postgres");如果使用AddDockerfile则无法实现

    // Aspire通过代码创建Dockerfile
#pragma warning disable ASPIREDOCKERFILEBUILDER001
    // 通过.AddDockerfileBuilder()
    builder.AddDockerfileBuilder("frontend", "../frontend", context =>
    {
        var build = context.Builder.From("node:22-alpine", "build");
        build.WorkDir("/app")
            .Copy("package*.json", "./")
            .Run("npm ci")
            .Copy(".", ".")
            .Run("npm run build");

        var runtime = context.Builder.From("nginx:alpine", "runtime");
        runtime.CopyFrom("build", "/app/dist", "/usr/share/nginx/html")
            .Expose(80);

        return Task.CompletedTask;
    }, stage: "runtime");
    // 通过.WithDockerfileBuilder()
    builder.AddContainer("frontend", "nginx:alpine")
        .WithDockerfileBuilder("../frontend", context =>
        {
            var stage = context.Builder.From("nginx:alpine", "runtime");
            stage.Copy(".", "/usr/share/nginx/html")
                .Expose(80);

            return Task.CompletedTask;
        }, stage: "runtime");
#pragma warning restore ASPIREDOCKERFILEBUILDER001
    // 通过.AddDockerfileFactory()
    var myAppContainer = builder.AddDockerfileFactory("myapp", "../myapp", async context =>
    {
        // Return Dockerfile content as a string.
        return """
        FROM node:22-alpine
        WORKDIR /app
        COPY . .
        RUN npm ci
        EXPOSE 3000
        CMD ["node", "server.js"]
        """;
    });
    // 通过.WithDockerfileFactory()
    builder.AddContainer("myapp", "placeholder")
    .WithDockerfileFactory("../myapp", async context =>
    {
        return """
            FROM nginx:alpine
            COPY dist/ /usr/share/nginx/html
            EXPOSE 80
            """;
    });
    // 如果Dockerfile使用参数arg，Aspire可以通过.WithBuildArg(...)传入值，下面相当于：docker build --build-arg GO_VERSION=1.22...
    var myGoApp = builder.AddDockerfile("mygoapp", "relative/context/path").WithBuildArg("GO_VERSION", "1.22");
    // .WithBuildArg()参数内可以使用Parameter Resource，Dockerfile定义：ARG GO_VERSION=1.22，然后FROM golang:${GO_VERSION}，则可以使用这个参数
    // Dockerfile定义：ARG GO_VERSION=1.22，然后FROM golang:${GO_VERSION}，则可以使用这个参数
    var goVersion = builder.AddParameter("goversion");
    myGoApp.WithBuildArg("GO_VERSION", goVersion);
    // Build Argument适用于构建Image时使用，而Environment Variable适用于Container运行时使用
    // 对于敏感数据，可以使用.WithBuildSecret(...)
    // Dockerfile使用RUN --mount=type=secret,id=ACCESS_TOKEN helloworld，Secret会被挂载到/run/secrets/ACCESS_TOKEN
    var accessToken = builder.AddParameter("accesstoken", secret: true);
    var myApp = builder.AddDockerfile("myapp", "relative/context/path").WithBuildSecret("ACCESS_TOKEN", accessToken);
}

// AppHost - Resource types - Container files
{
    // Aspire提供两套互补的API用于向容器中注入文件和目录
    // 1.WithContainerFiles：容器启动时向容器中注入文件（用于开发阶段aspire run）
    // 支持三种方式注入：
    // i.Inline entries方式，在代码中直接使用ContainerFileSystemItem定义文件内容和目录：
    builder.AddContainer("myapp", "myapp:latest")
    .WithContainerFiles("/app/config", [
        // 直接创建/app/config/appsettings.json的JSON配置文件
        new ContainerFile // 表示一个普通文件
        {
            Name = "appsettings.json",
            Contents = """
                {
                    "Logging": {
                        "LogLevel": {
                            "Default": "Information"
                        }
                    }
                }
                """,
            ContinueOnError = true, // 文件创建失败时，容器仍继续启动
            Owner = 0,// 设置文件UID，默认0
            Group = 0// 设置文件GID，默认0
        },
        // 直接创建/app/config/scripts/init.sh的Shell脚本，并设置执行权限
        new ContainerDirectory // 表示一个目录，可以包含任意数量的ContainerFileSystemItem，通过ContainerDirectory.GetFileSystemItemsFromPath()可以递归获取目录下的所有文件和子目录
        {
            Name = "scripts",
            Entries = [
                new ContainerFile
                {
                    Name = "init.sh",
                    Contents = "#!/bin/bash\necho 'Initializing...'",
                    // 如果没有显示设置Mode，则目录初始权限为0777减去umask，文件处理权限0666减去umask
                    // 即默认目录：owner->rwx、group->r-x、others->r-x，文件：owner->rw-、group->r--、others->r--
                    Mode = UnixFileMode.UserRead
                        | UnixFileMode.UserWrite
                        | UnixFileMode.UserExecute
                },
                new ContainerOpenSSLCertificateFile // 表示一个PEM编码的公钥证书
                {
                    Name = "ca-cert.pem",
                    Contents = "[pemCertificateString]"
                }
                // 除了把证书文件放入容器之外，Aspire还会自动在相同目录下创建OpenSSL兼容的符号链接：[subject hash].[n]，其效果相当于执行openssl rehash，这样，使用OpenSSL进行证书验证的程序就可以自动发现这个证书
            ]
        }
    ], defaultOwner: 0, defaultGroup: 0);// 支持设置所有创建文件和目录的默认UID/GID（默认0，即root:root）
    // ii.Source path方式，从宿主机文件系统复制到容器
    builder.AddContainer("myapp", "myapp:latest").WithContainerFiles("/app/config", "./config-files");// 如果source path不是绝对路径，则会解释为相对于AppHost项目目录的路径
    // iii.Async callback方式，通过异步callback在容器启动时动态生成文件（该方式则可以访问IServiceProvider、当前资源的IResource、AppHost 的资源模型等）
    builder.AddContainer("worker", "worker:latest")
    .WithContainerFiles("/app/config",
        async (context, cancellationToken) =>
        {
            var config = new
            {
                MachineName = Environment.MachineName,
                Timestamp = DateTime.UtcNow
            };
            return
            [
                new ContainerFile
                {
                    Name = "runtime-config.json",
                    Contents = System.Text.Json.JsonSerializer.Serialize(config)
                }
            ];
        });
    // 对于写入容器的数据，在同一个AppHost模式配置来说具有幂等性，以避免不必要的容器重建
    // 2.PublishWithContainerFiles：将一个资源容器中的文件复制到另一个资源容器中，作为构建产物（用于发布阶段aspire publish）
    // 一个经典的场景则是把前端嵌入后端，前端开发时独立运行，生产发布时把编译后的静态文件放进后端容器
    var frontend = builder.AddViteApp("frontend", "../frontend");
    builder.AddDotnetProject("project", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").PublishWithContainerFiles(frontend, "./wwwroot");
    // 同样可以把前端静态文件放进专门的反向代理容器
    var nginx = builder.AddYarp("gateway").PublishWithStaticFiles(frontend);
    // 默认情况下，Aspire会根据源资源配置的输出路径，从源容器中导出文件，如果希望指定源容器的复制目录文件，可使用.WithContainerFilesSource()
    frontend.WithContainerFilesSource("/app/dist");
    // 在添加新的源路径之前，使用.ClearContainerFilesSources()删除之前配置过的源路径
    frontend.ClearContainerFilesSources();
}

// AppHost - Resource types - Executable resources
{
    // Aspire支持托管外部执行程序，通过AddExecutable()让外部可执行程序与项目一起被Aspire管理
    // 不要求程序一定是Docker容器，也可以是运行在宿主机上的程序
    var nodeApp = builder.AddExecutable("frontend", "node", ".", "server.js");// 相当于node server.js
    var pythonApp = builder.AddExecutable("api", "python", ".", "-m", "uvicorn", "main:app", "--reload", "--host", "0.0.0.0", "--port", "8000");// 相当于python -m uvicorn main:app --reload --host 0.0.0.0 --port 8000
    // 跟其他资源一样，其依赖Resource的连接信息会通过环境变量传递
    var redis = builder.AddRedis("cache");
    redis.WithRepl();// 通过Dashboard中的REPL命令打开容器内置的客户端，而不需要在本地机器上额外安装数据库客户端
    pythonApp.WithReference(redis);// Python可以获得ConnectionStrings__cache环境变量
    // 指定环境变量，Python可以获得REDIS_HOST=<Redis host>和REDIS_PORT=<Redis port>
    pythonApp.WithEnvironment(context =>
    {
        context.EnvironmentVariables["REDIS_HOST"] = redis.Resource.PrimaryEndpoint.Property(EndpointProperty.Host);
        context.EnvironmentVariables["REDIS_PORT"] = redis.Resource.PrimaryEndpoint.Property(EndpointProperty.Port);
    });
    // Executable resource可以暴露HTTP Endpoint，供其他资源引用
    pythonApp.WithHttpEndpoint(port: 8080, name: "http");
    nodeApp.WithEnvironment("PY_RUL", pythonApp.GetEndpoint("http"));
    // Executable resource可以通过.PublishAsDockerFile()在发布阶段将其容器化，生成Dockerfile
    pythonApp.PublishAsDockerFile();// 可使用.WithDockerfileBaseImage()建立镜像信息，否则基础镜像默认使用.NET Runtime镜像
    // 在Executable的工作目录下创建Dockerfile，则可以定义Dockerfile，但是还是需要调用PublishAsDockerFile()
    pythonApp.PublishAsDockerFile(c => c.WithBuildArg("NODE_ENV", "production"));
}

// AppHost - Resource types - Interactive terminals
{
    // 如果应用是一个终端用户界面（TUI，Terminal User Interface）应用，或者是一个依赖Shell交互的应用，为资源添加.WithTerminal(...)，Aspire会为该资源提供一个交互式终端会话
    // 可以通过Aspire Dashboard或者aspire terminal CLI连接到这个终端，并像在本地终端中一样与应用进行交互
    var agent = builder.AddExecutable("agent", "my-agent", ".").WithTerminal(options =>
    {
        options.Columns = 120;// Terminal网格的初始列数，默认值120
        options.Rows = 30;// Terminal网格的初始行数，默认值30
        //options.ShowTerminalHost = false;// 是否在Dashboard和CLI的资源列表中显示隐藏的Terminal Host资源，默认false
    });
    // 应用启动后，可以在Aspire Dashboard中打开该资源的Terminal页面，执行aspire terminal attach agent，就可以像操作本地Shell一样与该应用交互
    // 当资源是一个需要交互操作的程序，而不是普通的后台服务时，可以考虑使用
    // 使用WithTerminal()后，目前版本Aspire会将资源作为一个普通进程运行，而不会自动附加IDE调试器，如果需要调试程序，可从IDE中手动附加
    // CLI可以通过aspire terminal attach agent --viewer以制度观察者身份加入，如果之后希望取得控制权，可以使用Ctrl+B T切换为primary（Terminal Session可以同时存在多个连接者，但是只有一个连接会拥有primary角色）
    // WithTerminal()并不是让Aspire另外启动一个Shell来运行该程序，Terminal中运行的就是资源本身，Aspire是直接让资源本身连接到PTY（Pseudo Terminal）
    // 如果资源配置了多个Replica，那么每个Replica都拥有独立的Terminal Session，连接特定Replica（Index从0开始）：aspire terminal attach agent --replica 1
    // aspire terminal命令用于管理交互式Terminal Session，不过由于目前是实验性API，该命令需要先启用：aspire config set features.terminalCommandsEnabled true
    // 启用后，可以使用aspire terminal ps查看Aspire中所有启用了Terminal的资源，然后使用aspire terminal attach <resource>连接到指定资源的Terminal，Ctrl+B D退出当前Terminal Session
    // 其他相关命令，如：aspire terminal ps --verbose查看更详细的Peer信息，aspire terminal ps --format json输出JSON，aspire terminal ps --format json | jq -c '.[] | { resourceName, isHostReachable }'配合jq
}

// AppHost - Project structure - C# - Aspire SDK
{
    // Aspire.AppHost.Sdk用于构建Aspire AppHost，目前支持两种形式：
    // 1..csproj项目
    // 顶层Project节点的Sdk属性中指定Aspire.AppHost.Sdk：<Project Sdk="Aspire.AppHost.Sdk/13.5.3">
    // 2.File-based App（基于单文件的AppHost）
    // 在源代码中使用：#:sdk Aspire.AppHost.Sdk@13.5.3
    // 定义SDK之后，该项目还会引用Aspire.Hosting.AppHost，这个包会引入Aspire所需的一系列相关依赖

    // AppHost中的每个<ProjectReference>并不会当成普通的项目引用，Aspire SDK会针对这个项目引用运行代码生成器，生成一个表示该项目的class
    // 该class实现IProjectMetadata，生成的项目元数据会用于填充Projects命名空间
    builder.AddDotnetProject("api", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj"); //Projects.AspNetAspire_Api就是根据项目引用自动生成的强类型项目元数据，而不是手动填写项目路径
                                                          // 如果只是需要普通的项目引用，无需作为资源进行编排，可以引用时设置：<ProjectReference Include="..\MyProject\MyProject.csproj" IsAspireProjectResource="false" />

    // 当AppHost引用项目时，跟根据项目名称生成Projects命名空间中的类型，如Presentation.Api.csproj会生成Projects.Presentation_Api
    // 当存在同名项目时会出现冲突，则可以手动指定生成的类型名称：<ProjectReference Include="..\Microservice1\Presentation.Api\Presentation.Api.csproj" AspireProjectMetadataTypeName="MicroService1" />

    // Aspire SDK会动态添加AppHost所需的一些依赖，如：Aspire Dashboard、DCP（Developer Control Plane）等
    // 其中DCP可以理解为Aspire本地开发环境中的底层控制平面，负责真正执行资源的创建、启动、停止、健康状态管理等工作

    // Aspire SDK可以从两种来源获取DCP、Dashboard等编排器依赖：
    // 1.Nuget包，如：Aspire.Hosting.Orchestration.*、Aspire.Dashboard.Sdk.*，随着Aspire SDK升级，这些组件的依赖版本也会变化
    // 2.Aspire CLI Bundle，使用已经安装Aspire CLI中包含的Bundle，DCP和Dashboard的版本则跟随Aspire CLI，当执行aspire update --self更新Aspire CLI时，对应的Bundle也会更新
    // 控制是否使用CLI Bundle（官方建议使用，并且未来也会转向以CLI Bundle作为依赖的主要来源）：
    // .csproj：
    // <PropertyGroup>
    //   <AspireUseCliBundle>true</AspireUseCliBundle>
    // </PropertyGroup>
    // File-based AppHost：
    // #:property AspireUseCliBundle=true
    // 当启用后，Aspire.AppHost.Sdk仍然负责设置AppHost所需的MSBuild属性和隐式引用Aspire.Hosting.AppHost，但是DCP、Dashboard则使用Aspire CLI中安装的版本
    // 当启用后，通过aspire run或aspire start启动AppHost时，Aspire CLI会自动将解析出来的Bundle路径通过环境变量ASPIRE_DCP_PATH以及ASPIRE_DASHBOARD_PATH传给AppHost
    // 当启用后，如果通过dotnet run启动AppHost时，Aspire SDK会自己解析并调用Aspire CLI，具体使用方式由<AspireCliInvocationMode>控制

    // AppHost SDK选择Aspire CLI执行AppHost方式如下（按顺序）：
    // 1.显式指定AspireCliPath：<AspireCliPath>/usr/local/bin/aspire</AspireCliPath>
    // 2.使用Dnx/DnxPinned：<AspireCliInvocationMode>Dnx</AspireCliInvocationMode>或者<AspireCliInvocationMode>DnxPinned</AspireCliInvocationMode>
    // 3.默认Path模式：从PATH环境变量中查找兼容的aspire
    // 显式指定Bundle所在目录：
    // <AspireCliBundlePath>/path/to/aspire/bundle</AspireCliBundlePath>
    // 如果Aspire CLI已经存在，但是对应的Bundle尚未解压，SDK会自动运行aspire setup完成Bundle的提取
    // Dnx模式使用没有固定版本号的Aspire CLI，如果项目存在.config/dotnet-tools.json并指定了Aspire CLI版本，则会遵循该版本，否则使用最新发布的包
    // DnxPinned模式始终调用与当前Aspire.AppHost.Sdk完全匹配版本的Aspire CLI，忽略.config/dotnet-tools.json的Aspire CLI版本指定
}

// AppHost - Project structure - C# - Aspire templates
{
    // Aspire提供了一系列项目模板去创建新的Aspire应用，模板位于Nuget包：Aspire.ProjectTemplates，分为两大类：
    // 1.Solution templates（解决方案模板）
    // 2.Project templates（项目模板）
    // 安装Aspire模板：dotnet new install Aspire.ProjectTemplates，指定版本：dotnet new install Aspire.ProjectTemplates::13.5.3
    // 除使用IDE外，可以使用aspire new通过交互模式创建Aspire应用，如果使用非交互模式则提供完整参数：aspire new aspire-starter --name MyApp --output ./projects
    // 新创建的Aspire应用通常使用HTTPS，因此第一次运行应用前，需要先信任Aspire的开发证书：aspire certs trust，这会让当前开发环境信任 Aspire/ASP.NET Core使用的本地开发HTTPS证书，否则可能会遇到NET::ERR_CERT_AUTHORITY_INVALID或者untrusted localhost certificate类问题
}

// AppHost - Project structure - C# - Service Defaults
{
    // Service Defaults本质上是一组默认服务配置的扩展方法，为应用统一配置OpenTelemetry、Health check、Service Discovery、HttpClient Service Discovery和弹性处理
    // 基于文件的AppHost（File-based AppHost）默认不会包含C#Service Defaults项目，可以执行：dotnet new aspire-servicedefaults -n YourAppName.ServiceDefaults创建一个Service Defaults项目
    // 当应用需要加入Aspire编排时，引用Service Defaults项目并调用builder.AddServiceDefaults();
}

// AppHost - Docker Compose - Migrate from Docker Compose
{
    // 从Docker Compose迁移到Aspire
    // Docker Compose使用声明式YAML，而Aspire则使用强类型代码
    // 在Docker Compose中服务通过容器名称访问，而Aspire则提供内置的Service Discovery，WithReference()会为应用配置服务发现以及连接信息
    // 在Docker Compose中通过depends_on控制启动顺序，而Aspire通过WaitFor()
}

// AppHost - Docker Compose - Docker Compose to AppHost
{
    // Docker Compose YAML语法与对应Aspire AppHost API的系统化映射

    // Docker Compose常见：
    // env_file:
    //     - .env
    // Aspire则通过：
    // .ConfigureEnvFile(env =>
    //  {
    //      // 配置环境文件
    //  })

    // 网络在Docker Compose需要指定，但是Aspire会自动处理

    // Docker Compose中访问http://api:5000，其中api是Compose Network中的Service Host Name，Aspire通过.GetHostAddressExpression(endpoint)获取
    // 如果Aspire自动生成的网络配置无法满足需求，可以通过以下方法定制最终生成的Docker Compose文件：
    // .ConfigureComposeFile(file =>
    //  {
    //      // 修改生成的 Compose 文件
    //  });

    // Docker Compose的Resource Limits在Aspire中尚未支持

    // 如果Docker Compose指定Restart Policy：restart: unless-stopped
    // Aspire如果最终生成Docker Compose，可以对生成的Compose Service进行修改（Aspire默认restart:no）：
    // .PublishAsDockerComposeService(
    //     (resource, service) =>
    //     {
    //         service.Restart = "unless-stopped";
    //     });

    // Aspire自带集成日志能力，无需使用Docker Compose的Logging

    // 一些常见的基础设施在Aspire也提供了集成，如image: postgres:15->builder.AddPostgres("name")、image: redis:7->builder.AddRedis("name")
}

// Extensibility - Custom resources
{
    // 构建自定义Aspire Resource
    // Aspire Resource都需要实现最基本的IResource接口和Resource类，以下是常用的Resource接口：
    // IResourceWithConnectionString：Resource向消费者提供Connection String
    // IResourceWithEndpoints：Resource拥有网络Endpoint
    // IResourceWithEnvironment：Resource可以配置环境变量
    // IResourceWithArgs：Resource可以接收命令行参数
    // IResourceWithWaitSupport：Resource支持WaitFor编排
    // IResourceWithParent：Resource拥有Parent Resource，用于生命周期绑定
    var customResource = builder.AddCustom("customresource");// 自定义资源示例

    // 自定义Resource在Aspire生命周期运行时行为，有两种主要方式：
    // 1.使用Eventing Subscriber（推荐）
    builder.Services.TryAddEventingSubscriber<CustomEventingSubscriber>(); //注册Eventing Subscriber
    // 2.使用Inline Event Subscription，详见AddCustom()扩展方法

    // 自定义Resource初始状态：
    builder.AddCustom("customresource").WithInitialState(new CustomResourceSnapshot
    {
        ResourceType = "Custom",
        CreationTimeStamp = DateTime.UtcNow,
        State = KnownResourceStates.NotStarted,
        Properties = [
            new(CustomResourceKnownProperties.Source, "Custom SMTP Server")
        ]
    });

    // 从Mainfest中排除Resource
    builder.AddCustom("customresource").ExcludeFromManifest();// 自定义Resource只用于本地开发，生产部署无需出现

    // Resource Relationships，描述Resource之间的自定义关系，Dashboard利用这个关系进行可视化（区别于.WithReference()具有服务发现意义等）
    builder.AddDotnetProject("project", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithRelationship(customResource, "publishes-to");// .WithRelationship()
    builder.AddDotnetProject("project", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithChildRelationship(customResource);// .WithChildRelationship()建立父子关系，相关Resource在Dashboard中按照层级组织

    //自定义图标，Dashboard中的Resource就会显示为图标，使用的是Fluent UI system icon
    builder.AddCustom("customresource").WithIconName("mail", IconVariant.Regular);// 图标样式模式Filled
}

// Extensibility - Interaction service
{
    // 交互服务通过Aspire.Hosting.IInteractionService提供了一套API，可以让Aspire AppHost提供以下操作：
    // * 向用户请求输入
    // * 请求用户确认某个操作
    // * 显示消息
    // * 显示通知
    // * 显示长时间操作的进度
    // * 在某些场景下让用户上传文件
    // 支持Dashboard（aspire run或直接启动AppHost）和CLI（aspire publish或aspire deploy）两种运行上下文
    var serviceProvider = builder.Build();
    var interactionService = serviceProvider.Services.GetRequiredService<IInteractionService>(); // IInteractionService通过DI获取
    if (interactionService.IsAvailable)// 要先检查Interaction Service是否可用
    {
        // Prompt
    }
    else
    {
        // 非交互模式下的处理方式
    }
    // Interaction Service提供以下主要方法：
    // 1.PromptMessageBoxAsync：显示消息对话框，支持Dashboard
    var result = await interactionService.PromptMessageBoxAsync(
    "Apply migrations",
    """
    The database schema is out of date.
    Would you like to apply pending migrations now?

    [Learn more about migrations](/extensibility/custom-resources/)
    """,
    new MessageBoxInteractionOptions
    {
        EnableMessageMarkdown = true,// 让消息内容支持Markdown
        PrimaryButtonText = "Apply",
        SecondaryButtonText = "Skip",
        ShowSecondaryButton = true
    });
    if (result.Data)
    {
        // User clicked "Apply"
        // Run migrations.
    }
    else
    {
        // User either dismissed the dialog without making a choice, or clicked "Skip".
        // Continue without migrating.
    }
    // 2.PromptNotificationAsync：显示通知，支持Dashboard
    await interactionService.PromptNotificationAsync(
    title: "Success",
    message: "Your operation completed successfully.",
    options: new NotificationInteractionOptions
    {
        Intent = MessageIntent.Success,
        LinkText = "View Details",
        LinkUrl = "/"
    });
    // 3.PromptConfirmationAsync：请求确认，支持Dashboard
    var resetConfirmation = await interactionService.PromptConfirmationAsync(
    title: "Confirm Reset",
    message: "Are you sure you want to reset the `development-database`? This action **cannot** be undone.",
    options: new MessageBoxInteractionOptions
    {
        Intent = MessageIntent.Confirmation,
        PrimaryButtonText = "Reset",
        SecondaryButtonText = "Cancel",
        ShowSecondaryButton = true,
        EnableMessageMarkdown = true
    });
    if (resetConfirmation.Data)
    {
        // Perform the reset operation...
    }
    // 4.PromptInputsAsync：请求多个输入，支持Dashboard、CLI
    var inputs = new List<InteractionInput>
    {
        new()
        {
            Name = "AppName",
            Label = "Application Name",
            // Text-文本框、SecretText-密码框、Choice-下拉选择、Boolean-Checkbox、Number-数字输入框、File-文件选择器
            InputType = InputType.Text,
            Required = true,// 输入验证-必填
            MaxLength = 50,// 输入验证-最大长度
            Placeholder = "my-app"
        },
        new()
        {
            Name = "Environment",
            Label = "Environment",
            InputType = InputType.Choice,
            Required = true,
            Options =
            [
                new("dev", "Development"),
                new("staging", "Staging"),
                new("test", "Testing")
            ]
        },
        new()
        {
            Name = "InstanceCount",
            Label = "Instance Count",
            InputType = InputType.Number,
            Required = true,
            Placeholder = "1"
        },
        new()
        {
            Name = "EnableMonitoring",
            Label = "Enable Monitoring",
            InputType = InputType.Boolean,
            Required = false
        },
        new()
        {
            Name = "DatabaseVersion",
            InputType = InputType.Choice,
            Label = "Database Version",
            Required = true,
            // 动态输入，即输入框的选项依赖之前的输入
            DynamicLoading = new InputLoadOptions
            {
                LoadCallback = async context =>
                {
                    var env = context.AllInputs["Environment"].Value ?? string.Empty;
                    context.Input.Options = [new(env, env)];
                },
                DependsOnInputs = ["Environment"],// 指定依赖的Inputs，这里当Environment发生变化时，会触发LoadCallback
                AlwaysLoadOnStart = true // 交互开始时就会执行LoadCallback
            }
        }
    };
    // 自定义输入验证，错误会显示在对应的输入字段旁边
    var validationOptions = new InputsDialogInteractionOptions
    {
        ValidationCallback = async context =>
        {
            var passwordInput = context.Inputs["Password"];
            var confirmPasswordInput = context.Inputs["ConfirmPassword"];

            // Validate password strength
            if (passwordInput.Value is { Length: < 8 })
            {
                context.AddValidationError(passwordInput, "Password must be at least 8 characters long");
            }

            // Validate password confirmation
            if (passwordInput.Value != confirmPasswordInput.Value)
            {
                context.AddValidationError(confirmPasswordInput, "Passwords do not match");
            }

            await Task.CompletedTask;
        }
    };
    var appConfigurationInput = await interactionService.PromptInputsAsync(
    title: "Application Configuration",
    message: "Configure your application deployment settings:",
    inputs: inputs,
    options: validationOptions);
    if (!appConfigurationInput.Canceled)
    {
        // 通过Data[name]获取用户的输入值
        var appName = appConfigurationInput.Data["AppName"].Value;
        var environment = appConfigurationInput.Data["Environment"].Value;
        var instanceCount = int.Parse(appConfigurationInput.Data["InstanceCount"].Value ?? "1");
        var enableMonitoring = bool.Parse(appConfigurationInput.Data["EnableMonitoring"].Value ?? "false");
    }
    // 5.PromptInputAsync：请求一个输入，支持Dashboard、CLI
    var fileInput = new InteractionInput
    {
        Name = "ConfigFile",
        InputType = InputType.File,
        Label = "Configuration file",
        Placeholder = "Select a file to import",
        Required = true,
        FileFilter = ".json,.yaml,.yml",// 限制可以选择的文件类型，采用与HTML accept 属性类似的格式
        MaxFileSize = 10 * 1024 * 1024, // 限制文件大小，单位是字节
        AllowMultipleFiles = true // 用户可以一次选择多个文件
    };
    var uploadResult = await interactionService.PromptInputAsync(
    "Import configuration",
    "Select a configuration file to import.",
    fileInput);
    if (uploadResult.Canceled)
    {
        // return CommandResults.Failure("Canceled");
    }
    var file = uploadResult.Data?.Files?[0];
    if (file is null)
    {
        // return CommandResults.Failure("No file uploaded");
    }
    else
    {
        // Read all file content as bytes
        var content = await file.ReadAllBytesAsync();
    }
    // 6.PromptProgressAsync：显示进度，支持Dashboard
#pragma warning disable ASPIREINTERACTION001
    // 方式一，使用work callback显示进度
    var progressResult = await interactionService.PromptProgressAsync(
    "Please wait while resources are being downloaded...",
    new ProgressInteractionOptions
    {
        Title = "Downloading resources",
        PrimaryButtonText = "Cancel",
        // Work执行完成后自动关闭Dialog，用户点击Cancel则progress.CancellationToken会被取消
        Work = async progress =>
        {
            // await DownloadResourcesAsync(progress.CancellationToken);
        }
    });
    if (progressResult.Canceled)
    {
        // User clicked the cancel button.
    }
    // 方式二，不使用work callback，自己管理
    using var cts = new CancellationTokenSource();
    var progressTask = interactionService.PromptProgressAsync("Processing data...", cancellationToken: cts.Token);
    // await DoWorkAsync(cancellationToken);// 执行工作
    cts.Cancel();// 工作完成后关闭Progress Dialog
    await progressTask;
#pragma warning restore ASPIREINTERACTION001
    // 任何支持callback的IResourceBuilder<T>扩展方法都可以使用Interaction Service，主要场景有三个：
    // 1.Custom resource types
    // 2.Custom resource commands（如果Resource添加了Dashboard/CLI Command，也可以在Command中使用Interaction Service，注意CLI中执行Command时不一定存在交互环境，即interactionService.IsAvailable==false）
    // 3.Publish and deploy workflows
}

// Extensibility - Custom resource commands
{
    // 为资源添加自定义命令，让开发者直接从Aspire Dashboard或CLI对资源执行一些操作，如：执行数据库迁移、清空Redis缓存等
    var cache1 = builder.AddRedis("cache1").WithClearCommand();
    var cache2 = builder.AddRedis("cache2").WithClearCommand();
    // 自定义命令添加到AppHost后，可以在Dashboard的对应Resource的Actions看到命令按钮，点击即执行

    // 除了从Dashboard手动执行命令外，还可以通过ResourceCommandService以编程方式执行命令，如：一个自定义命令需要调用另一个命令、自动化执行某个资源操作等
    // 如果资源有多个Replica，所有Replica会并行执行
    var project = builder.AddDotnetProject("project", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
    .WithReference(cache1)
    .WithReference(cache2)
    .WithCommand("reset-all", "Reset Everything", async (context) =>
    {
        var commandService = context.Services.GetRequiredService<ResourceCommandService>();

        context.Logger.LogInformation("Starting full system reset...");

        var clearResult1 = await commandService.ExecuteCommandAsync(
            resource: cache1.Resource,
            commandName: "clear-cache");

        var clearResult2 = await commandService.ExecuteCommandAsync(
            resource: cache2.Resource,
            commandName: "clear-cache");

        // 也可以通过Resource ID和命令名称执行
        var result = await commandService.ExecuteCommandAsync(
            resourceId: "cache1",
            commandName: "clear-cache");

        if (!clearResult1.Success || !clearResult2.Success)
        {
            return CommandResults.Failure("System reset failed");
        }

        // 获取用户的输入参数
        // 注意：GetInt32()、GetDouble()、GetBoolean()在参数缺失或无法转换时会抛出异常，可以先使用GetString()再进行解析
        var text = context.Arguments.GetString("text");

        context.Logger.LogInformation("System reset completed successfully");
        return CommandResults.Success();

        // 自定义命令返回Success/Failure时还可以返回实际数据
        return CommandResults.Success(
                message: "Access token issued.",
                result: "",
                resultFormat: CommandResultFormat.Json,// 支持Text、Json、Markdown
                displayImmediately: true);// 命令执行完成后立即打开结果窗口，false则需要用户点击后查看
        // 还可以返回Canceld
        return CommandResults.Canceled();
        // 当资源有多个Replica时，只有一个成功返回的结果会传递给调用者，其余结果丢弃

        // 注册到资源上的命令，可以通过Aspire CLI执行：
        // aspire resource <resource-name> <command-name> [--apphost <path>]
        // 例如：aspire resource cache clear-cache
        // CLI会把状态信息、命令结果分开输出，ExecuteCommandResult的Message输出到stderr，Data.Value输出到stdout
        // 因此可以通过脚本对结果进行处理，例如命令返回JSON：
        // aspire resource cache issue-access-token | jq -r .token
        // 可以直接得到该token：ey7WqGxk2vL...
        // 这样可以把Aspire自定义命令直接集成到shell、自动化脚本等场景中
        // 也可以根据退出码判断执行结果：
        // if aspire resource db migrate > migrations.json; then
        //     echo "Applied $(jq length migrations.json) migrations."
        // else
        //     echo "Migration failed — see error above."
        //     exit 1
        // fi
        // 成功返回0，失败或取消返回非0
    },
    commandOptions: new CommandOptions
    {
        // 自定义命令还可以接受用户输入参数
        // Dashboard根据这些参数自动生成输入对话框
        // CLI则会转换为--<name> <value>形式的命令行参数
        // 每个InteractionInput都对应一个输入字段，属性如下：
        // Name：参数唯一名称
        // Label：Dashboard中显示的标签
        // InputType：输入控件类型
        // Value：默认值
        // Required：是否必填
        // MaxLength：最大长度
        // Options：列表，Choice类型的可选项
        // InputType支持如下类型：
        // Text：单行文本框，CLI：--name value，内置验证：Required、MaxLength
        // Number：数字输入框，CLI：--name value，内置验证：必须是数字
        // Boolean：Checkbox，CLI：--name / --name value，内置验证：必须是true/false
        // Choice：下拉框，CLI：--name value，内置验证：必须匹配Options
        // SecretText：密码输入框，CLI：--name value，内置验证：Required、MaxLength
        // 如果命令参数名称与Aspire CLI的参数冲突，可以使用--分隔开（--后面的参数会被传递到自定义命令），如：aspire resource myservice configure -- --log-level Debug
        // CLI在参数传递给AppHost前会先进行解析和验证，如果参数缺失，命令不会进入executeCommand
        Arguments =
        [
            new InteractionInput
            {
                Name = "text",
                Label = "Message",
                InputType = InputType.Text,
                Required = true,
                MaxLength = 200
            }
        ],
        // 除了InteractionInput自带的验证，还可以添加服务器端自定义验证
        // 如果验证失败，Dashboard输入框保持打开，并在对应字段旁显示错误，CLI/MCP命令返回非0状态，并将字段错误输出到stderr
        ValidateArguments = context =>
        {
            var target = context.Inputs.GetString("target");
            if (string.Equals(target, "prod", StringComparison.OrdinalIgnoreCase))
            {
                context.AddValidationError("target", "Target must not be 'prod'.");
            }

            return Task.CompletedTask;
        },
        // 默认通过WithCommand注册的命令同时对Dashboard、API/MCP可见，可以通过Visibility控制
        Visibility = ResourceCommandVisibility.UI | ResourceCommandVisibility.Api,// （也是默认值）
        // 自定义命令执行时间较长时，可以在Dashboard中显示Progress对话框，命令完成自动关闭
        Progress = new CommandProgressOptions
        {
            Title = "Seeding",
            Message = "Populating database with sample data...",
            // 默认显示Cancel按钮，用户点击后会通过ExecuteCommandContext.CancellationToken取消命令
            // 如果需要更加复杂的Progress控制，可以使用之前提到的IInteractionService.PromptProgressAsync
            HideCancelButton = false
        }
    });

#pragma warning disable ASPIREPROCESSCOMMAND001
    var cache3 = builder.AddRedis("cache3")
        // WithProcessCommand专门用于执行本地进程命令的辅助API，点击自动执行AppHost主机上的进程（适合固定命令）
        .WithProcessCommand(
            commandName: "dotnet-version",
            displayName: "Show .NET version",
            // executablePath支持：
            // 1.绝对路径或包含路径分隔符，直接使用该路径
            // 2.程序名称，会从AppHost进程的PATH中搜索，Windows下还会根据PATHEXT尝试扩展名
            executablePath: "dotnet",
            arguments: ["--version"])
        // 如果进程需要根据用户运行时输入动态生成，应该使用WithProcessCommand()（适合运行时动态生成命令）
        // Dashboard会先弹出参数输入框，用户输入的参数随后会进入ExecuteCommandContext
        .WithProcessCommand(
            commandName: "seed-data",
            displayName: "Seed data",
            // ProcessCommandSpec用来描述要执行的进程，属性：
            // 1.Executable path：要执行的程序路径
            // 2.Arguments：传递给程序的参数列表
            // 3.Environment variables：子进程环境变量
            // 4.Inherit environment variables：是否继承AppHost环境变量，默认true
            // 5.Standard input content：启动后写入stdin的内容
            // 6.Working directory：工作目录，默认AppHost目录
            // 7.Kill entire process tree：取消/释放时是否终止整个子进程树，默认true
            processSpecFactory: context => new ProcessCommandSpec("dotnet")
            {
                Arguments =
                [
                    "run",
                    "--project",
                    "tools/SeedData",
                    "--",
                    context.Arguments.GetString("dataset") ?? "small",
                ],
                EnvironmentVariables = { ["ConnectionStrings__db"] = "Host=localhost;Database=db" },
            },
            // ProcessCommandOptions控制进程执行完成之后，Aspire 如何处理结果，属性：
            // 1.MaxOutputLineCount：最大捕获输出行数，默认50（超过会被丢弃）
            // 2.DisplayImmediately：是否执行完成后立即在 Dashboard 显示结果，默认true
            // 3.SuccessExitCodes：哪些Exit Code算成功，默认[0]
            commandOptions: new ProcessCommandOptions
            {
                MaxOutputLineCount = 20,
                Arguments =
                [
                    new InteractionInput { Name = "dataset", Label = "Dataset", InputType = InputType.Text, Required = true },
                ],
            });
#pragma warning restore ASPIREPROCESSCOMMAND001
}

// Extensibility - Custom HTTP commands
{
    // 使用WithHttpCommand为资源添加自定义HTTP命令，是基于自定义资源命令的进一步封装
    // 如果应用已经提供了某个API，可以把API暴露成Dashboard的一个按钮，如：触发数据库Migration、执行某个管理操作等
    // 本质是点击Dashboard的一个命令，然后Aspire向指定资源发送HTTP请求
    // WithHttpCommand()有两种主要重载：
    // 1.通过endpointName指定Endpoint名称
    // 2.通过endpointSelector，在回调函数运行时选择Endpoint
    // 两种方式最终都使用HttpCommandOptions来配置HTTP Command
    // HTTP Command默认没有超时
    builder.Services.AddHttpClient("commands-with-timeout", client =>
    {
        client.Timeout = TimeSpan.FromSeconds(30);
    });
    builder.AddDotnetProject("api", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
    .WithHttpCommand(
        path: "/cache/invalidate",// http请求路径
        displayName: "Invalidate cache",
        commandOptions: new HttpCommandOptions
        {
            Description = """
                Invalidates the API cache. All cached values are cleared!
                """,
            // 发送请求前的回调函数
            PrepareRequest = (context) =>
            {
                context.Request.Headers.Add("X-CacheInvalidation-Key", "[Key]");
                return Task.CompletedTask;
            },
            IconName = "DocumentLightning",
            IsHighlighted = true,
            HttpClientName = "commands-with-timeout",// 可以通过指定一个HttpClient来设定超时
            Method = HttpMethod.Post,
            // 默认情况下，HTTP Command只根据HTTP状态码判断命令是否成功，且不会把Response Body当作命令结果返回
            // 如果需要Dashboard显示API返回的数据，需要配置ResultMode，有四种模式：
            // 1.None：默认值，不捕获Response Body
            // 2.Auto：根据Content-Type自动判断，Json类型包括：application/json、application/*+json，文本类型包括：text/*、XML、application/x-www-form-urlencoded，其他默认不会捕获
            // 3.Json：无论Content-Type，都按JSON返回
            // 4.Text：无论Content-Type，都按普通文本返回
            ResultMode = HttpCommandResultMode.Auto,
            // 如果使用ResultMode不足以满足，还可以使用GetCommandResult自定义结果处理，将HTTP Response转换为执行结果CommandResult
            GetCommandResult = (context) =>
            {
                return Task.FromResult(CommandResults.Success());
            }
        });
}

// Extensibility - Custom resource URLs
{
    // 从Dashboard直接访问某个资源的特定路径，可为资源定义自定义URL，如：https://localhost:12345/scalar
    // 自定义URL不一定必须绑定到某个Endpoint，也可以定义一个与Endpoint无关的URL
    // 自定义资源URL只在run模式下可用

    // 默认情况下，Project Resource会根据已有配置确定Endpoint的Host和Port
    // 例如ASP.NET Core项目会通过Kestrel配置、launchSettings.json、Aspire的Endpoint配置来确定Host和Port，并自动显示在Dashboard中
    // 但是可以通过WithEndpoint显式定义Endpoint，Aspire则会根据配置生成默认URL，例如下面的：http://localhost:5000
    builder.AddDotnetProject("api1", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithEndpoint(
        targetPort: 8080,
        port: 5000,
        name: "http");
    // 使用WithHttpEndpoint()/WithHttpsEndpoint()，则Aspire负责分配Host和Port
    builder.AddDotnetProject("api2", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithHttpEndpoint()
        .WithHttpsEndpoint();

    // 支持自定义资源URL有三种Resource：
    // 1.ContainerResource（容器资源）
    // 2.ExecutableResource（主机上的可执行程序）
    // 3.ProjectResource（.NET项目资源）
    // 可以使用以下API：
    // 1.WithUrl()：添加一个URL
    // 2.WithUrlForEndpoint()：修改某个已有Endpoint对应的URL
    // 3.WithUrls()：批量处理资源的多个URL
    // 给资源添加一个名为Admin Portal的自定义URL，路径为/admin，假设API的Endpoint是https://localhost:12345，那么Dashboard中就可以通过入口访问https://localhost:12345/admin
    builder.AddDotnetProject("api3", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithUrl("/admin", "Admin Portal");
    // 假设api项目已经配置了https的Endpoint，可以通过WithUrlForEndpoint()修改Endpoint对应的URL（对应已经存在的Endpoint，在Dashboard中修改为指向/scalar的快捷入口）
    builder.AddDotnetProject("api4", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithUrlForEndpoint("https", url =>
        {
            url.DisplayText = "Scalar (HTTPS)";// 设置Dashboard中显示的名称
            url.Url = "/scalar";// 指定URL路径
        });
    // 处理资源的多个URL，如果某个URL没有显示名称，就根据它的Scheme自动生成
    builder.AddDotnetProject("api4", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithUrls(context =>
        {
            // context.Urls用于访问资源的URL列表
            foreach (var url in context.Urls)
            {
                if (string.IsNullOrEmpty(url.DisplayText))
                {
                    url.DisplayText = $"API ({url.Endpoint?.Scheme?.ToUpper()})";
                }
            }
            // 无需遍历，直接获取指定名称的Endpoint
            var httpsEndpoint = context.GetEndpoint("https");
        });

    // 自定义URL并不是在AppHost启动时立即全部生效，而是在生命周期中的BeforeResourceStartedEvent阶段执行URL customization callback
    // 如果自定义URL与某个Endpoint关联，URL会在Endpoint真正可用后，才会变为active，并显示在Dashboard中
    // 如果自定义URL不与某个Endpoint关联，URL会在Resource进入Running状态后才会变为active，并显示在Dashboard
    // 以上策略是为了避免Dashboard提前显示一个实际还无法访问的URL
}

// Extensibility - Multi-language integrations
{
    // Aspire Hosting Integration本质上是用于扩展AppHost的C#库，可以向AppHost增加新的Resource类型
    // 默认情况下，这些Integration只能在C#的AppHost中使用
    // 可以使用ATS（Aspire Type System，Aspire 类型系统）Attribute为API添加元数据，使其能够被TypeScript的AppHost使用（未来会支持更多其他的编程语言）
}

// Testing - Overview
{
    // Aspire支持对分布式应用（distributed applications）进行自动化测试，核心支持来自于Nuget包：Aspire.Hosting.Testing
    // 这个包提供了DistributedApplicationTestingBuilder创建一个用于测试的AppHost
    // 与普通的单元测试不同，Aspire的测试能主要针对整个分布式应用的黑盒集成测试（closed-box integration testing）
    // 测试的默认行为：
    // 1.关闭Dashboard
    // 2.随机分配Resource的端口
    // 3.使用Service Discovery
    // 4.测试结束会自动清理应用Resource

    // Aspire测试场景：
    // 1.端到端测试，如：验证整个分布式应用是否能够正常功能
    // 2.测试服务之间的交互，如：验证API能否连接PostgreSQL
    // 3.测试真实数据库，如：Aspire真正启动PostgreSQL然后测试读取操作，可以发现Mock无法发现的问题
    // 如果只是单独测试某一个项目或组件则无需使用Aspire测试

    // Aspire测试的应用都是独立进程运行的，因此测试代码不能直接访问被测试应用内部代码
    // Aspire测试不能直接Mock、Substitute或替换DI Service
    // DistributedApplicationTestingBuilder提供了一些配置项，用于控制测试环境的行为，例如：Port是否随机、Dashboard是否启用、其他测试运行参数等
    // 默认的随机端口是为了在多个测试实例并行运行时不会互相干扰，可以通过DcpPublisher:RandomizePorts=false禁用端口随机化：
    // var builder = await DistributedApplicationTestingBuilder
    // .CreateAsync<Projects.MyAppHost>(
    //     [
    //         "DcpPublisher:RandomizePorts=false"
    //     ]);
    // 默认Dashboard关闭，可以通过DisableDashboard配置打开：
    // var builder = await DistributedApplicationTestingBuilder
    // .CreateAsync<Projects.MyAppHost>(
    //     args: [],
    //     configureBuilder: (appOptions, hostSettings) =>
    //     {
    //         appOptions.DisableDashboard = false;
    //     });
}

// Testing - Write your first test
{
    // 为Aspire应用创建一个测试项目，并使用xUnit编写和运行测试
    // 不是传统意义上的Unit Test，而是针对整个分布式应用的功能测试/集成测试，验证组件之间能够正常协作
    // DistributedApplicationTestingBuilder可以理解为Aspire专门提供的分布式应用测试宿主（Test Host），它负责：
    // 1.创建测试环境
    // 2.启动AppHost
    // 3.管理AppHost的生命周期
    // 4.管理AppHost创建出来的各种资源
    // 5.让测试代码可以访问这些资源
    // 6.在测试结束后清理测试环境
    // 测试代码同样是把整个Aspire应用环境启动起来，实际上是在已有AppHost模型上增加一层测试能力
    // 可以在创建Aspire项目的时候同时创建测试项目，也可以通过dotnet new在Aspire项目上创建一个新的测试项目：
    // xUnit：dotnet new aspire-xunit -o xUnit.Tests
    // MSTest：dotnet new aspire-mstest -o MSTest.Tests
    // NUnit：dotnet new aspire-nunit -o NUnit.Tests
    // 详细请看测试项目类WebTests.cs
}

// Testing - Manage the AppHost in tests
{
    // 使用Aspire编写功能测试或集成测试时，通过优化AppHost实例的管理去提高测试性能，主要有四个方面：
    // 1.使用DistributedApplicationTestingBuilder
    // 2.向AppHost传递参数
    // 3.使用DistributedApplicationFactory获得更精细的控制
    // 4.利用生命周期方法修改AppHost的创建过程
    // 详细请看测试项目类WebTestsWithLifetime.cs
}

// Testing - Access resources in tests
{
    // Aspire提供了相应的测试API直接访问Resource
    // 详细请看测试项目类AccessResource.cs
}

// Testing - Advanced testing scenarios
{
    // 在集成测试中，并非每个测试都需要完整启动所有Resource，可使用以下方案
    // 1.在AppHost中使用.WithExplicitStart()将其标记为显式启动，则测试阶段也不会自动启动
    // 2.根据配置决定：
    if (builder.Configuration.GetValue("AddCache", true))
    {
        var db = builder.AddRedis("cache");
    }
    // 然后在DistributedApplicationTestingBuilder中传入参数AddCache=false
    // 3.移除Annotation，详细请看测试项目类AdvancedTestingScenarios.cs
    // 详细请看测试项目类AdvancedTestingScenarios.cs

    // File-based AppHost目前不能使用DistributedApplicationTestingBuilder，即无法编写自动化集成测试
}

// Testing - Testing in CI/CD pipelines
{
    // 在CI/CD Pipeline中运行集成测试可能会遇到一些本地环境没有的问题
    // 运行Aspire测试的CI环境必须提供Container Runtime，比如Docker
    // 如果使用GitHub Actions，并且Aspire测试需要运行Linux Container，推荐使用：runs-on: ubuntu-latest（GitHub托管的Ubuntu Runner默认提供Docker，因此可以直接运行Linux Container）
    // 例如：
    // jobs:
    //   test:
    //     runs-on: ubuntu-latest
    //     steps:
    //       - uses: actions/checkout@v4
    //       - name: Setup .NET
    //         uses: actions/setup-dotnet@v4
    //         with:
    //           dotnet-version: '10.x'
    //       - name: Run tests
    //         run: dotnet test
    // 所有Resource Waiting和AppHost启动操作都应该设置明确的Timeout，主要通过CancellationTokenSource
    // CI测试中建议不要关闭随机端口
    // 以下是GitHub Actions的CI示例：
    // name: Integration Tests
    // on:
    //   push:
    //     branches: [main]
    //   pull_request:
    //     branches: [main]
    // jobs:
    //   test:
    //     runs-on: ubuntu-latest
    //     steps:
    //       - uses: actions/checkout@v4
    //       - name: Setup .NET
    //         uses: actions/setup-dotnet@v4
    //         with:
    //           dotnet-version: '10.x'
    //       - name: Restore dependencies
    //         run: dotnet restore
    //       - name: Build
    //         run: dotnet build --no-restore
    //       - name: Run integration tests
    //         env:
    //           # Azure credentials (optional—skip Azure tests if not set)
    //           AZURE_CLIENT_ID: ${{ secrets.AZURE_CLIENT_ID }}
    //           AZURE_TENANT_ID: ${{ secrets.AZURE_TENANT_ID }}
    //           AZURE_CLIENT_SECRET: ${{ secrets.AZURE_CLIENT_SECRET }}
    //           AZURE_SUBSCRIPTION_ID: ${{ secrets.AZURE_SUBSCRIPTION_ID }}
    //         run: dotnet test --no-build --verbosity normal
    //         timeout-minutes: 30
}

// Architecture and internals - Overview
{
    // 资源（Resource）是应用模型的基本构建单元，可以表示服务、容器、可执行程序以及外部集成等抽象概念
    // 假设应用包含以下资源：
    // 1.数据库：PostgreSQL
    // 2.缓存：Redis
    // 3.AI服务：Ollama或OpenAI
    // 4.后端：ASP.NET Core Minimal API
    // 5.前端：React应用
    // 在运行模式下，AppHost可以通过容器在本地启动PostgreSQL数据库和Redis缓存
    // 在发布模式下，它则可以生成部署到Azure PostgreSQL和Azure Redis Cache所需的部署产物

    // 运行模式（Run mode）
    // 默认模式，适用于本地开发和测试，Aspire AppHost会编排应用模型中的所有资源，以便开发者快速迭代和调试

    // 发布模式（Publish mode）
    // 根据目标环境生成可以用于部署的产物，Aspire AppHost会将应用模型转换为不同类型的输出，例如：
    // Kubernetes manifests
    // Terraform配置
    // Bicep/ARM模板
    // Docker Compose文件
    // CDK构造对象

    // AppHost并不是生产环境的运行时，它是一个面向开发阶段的编排工具，旨在简化应用在本地运行和调试的过程
}

// Architecture and internals - Multi-language architecture
{
    // Aspire支持使用多种编程语言编写AppHost
}

// Architecture and internals - Resource model
{
    // Aspire的AppHost由一组资源（Resources）组成，这组资源被称为资源模型（Resource Model）
    // 在Aspire中，资源是对分布式应用进行建模的基本单位
    // Aspire中的资源实现IResource 接口，大多数内置资源则继承自基类Resource

    // 资源的元数据通过Annotations（注解）表达，注解是实现IResourceAnnotation接口的强类型对象

    // 所有资源在被添加到应用图时，初始状态都是Unknown
    // 已知资源状态：
    // Exited：执行已经结束
    // FailedToStart：资源在启动初始化阶段失败
    // Finished：资源已成功执行完毕
    // Hidden：资源存在于模型中，但会刻意从仪表板界面中隐藏
    // NotStarted：资源已经定义，但尚未被安排启动
    // Running：资源已成功启动
    // RuntimeUnhealthy：容器或宿主运行时环境（例如 Docker daemon）不可用，导致资源无法启动
    // Starting：资源正在启动，尚未确认就绪
    // Stopping：资源正在正常关闭
    // Unknown：资源刚加入资源图时的默认状态，尚未计划执行
    // TerminalStates：终止状态列表，例如 Finished、Exited和FailedToStart
    // Waiting：正在等待依赖资源就绪，例如使用.WaitFor(...)时

    // 内置资源类型：
    // ContainerResource：将Docker容器作为资源运行
    // ExecutableResource：将任意可执行程序或脚本作为资源启动
    // ProjectResource：直接运行.NET项目，包含构建和启动流程
    // ParameterResource：表示一个参数或配置值

    // 已知生命周期事件：
    // 1.InitializeResourceEvent：资源首次创建时触发，用于启动该资源的生命周期
    // 2.ConnectionStringAvailableEvent：连接字符串准备就绪时触发，使依赖资源能够根据该资源的输出动态建立连接
    // 3.ResourceEndpointsAllocatedEvent：endpoint分配完成且可以成功解析时触发
    // 4.BeforeResourceStartedEvent：资源即将启动时触发，提供最后一次动态配置或验证的机会
    // 5.ResourceReadyEvent：资源被认定为“就绪”时触发，从而解除等待该资源的依赖项

    // 除了生命周期事件，Aspire还通过异步状态快照（State snapshots）持续报告资源状态
    // ResourceNotificationService负责处理状态快照更新

    // Aspire集成了.NET Health Checks，用于在资源启动后监控其状态
    // 1.当资源进入Running状态时，Aspire会检查该资源是否具有健康检查注解，通常通过.WithHealthCheck(...)添加
    // 2.如果配置了健康检查，Aspire会开始定期执行检查，只有当检查成功通过后，资源才会被视为完全就绪，资源健康后，Aspire会自动发布ResourceReadyEvent
    // 3.如果没有配置健康检查，那么资源进入Running状态后就会立即被视为就绪。Aspire会立即发布ResourceReadyEvent

    // Aspire支持按资源分别记录日志，日志会显示在控制台窗口中，也可以显示在开发者仪表板中
    // 对于内置资源，Aspire会捕获并转发以下输出：
    // 1.容器的stdout和stderr，例如Docker容器的输出
    // 2.可执行程序或 .NET项目的进程输出
    // 对于自定义资源，开发者可以使用ResourceLoggerService直接向资源的日志流写入内容
    // var logger = resourceLoggerService.GetLogger(myResource);
    // logger.LogInformation("Starting provisioning…");
    // 常用资源日志API：
    // 1.ResourceLoggerService.GetLogger(IResource)：返回一个作用域化的ILogger
    // 2.ResourceLoggerService.WatchAsync：以流的形式读取日志行

    // Aspire定义了一组可选的标准接口，使资源能够以结构化、可发现的方式声明自身能力：
    // IResourceWithArgs：为启动项目或可执行程序提供额外的命令行参数
    // IResourceWithConnectionString：提供连接字符串，供其他资源连接使用
    // IResourceWithEndpoints：暴露端口、URL 或连接点，供其他资源使用
    // IResourceWithEnvironment：支持为资源设置环境变量
    // IResourceWithServiceDiscovery：注册服务主机名和元数据，供其他资源发现服务
    // IResourceWithWaitSupport：支持等待其他资源
    // IResourceWithWithoutLifetime：表示该资源没有生命周期，例如连接字符串或参数
}

// Architecture and internals - Resource hierarchies
{
    // Aspire支持为资源建立父子关系，主要有两个用途：
    // 1.生命周期包含（Lifecycle Containment）：子资源的执行生命周期与父资源关联，父资源启动、停止或发生故障时，相应的影响可以自动传递给子资源
    // 2.仪表板可视化（Dashboard Visualization）：子资源会嵌套显示在父资源下方

    // 当资源实现IResourceWithParent接口时，表示它与父资源存在真正的包含关系，子资源的生命周期受父资源控制：
    // 1.启动：子资源只有在父资源启动之后才会启动
    // 2.关闭： 如果父资源停止或被移除，子资源也会自动停止
    // 3.故障传播： 如果父资源进入终止性故障状态，例如FailedToStart，依赖于该父资源的子资源也会停止
    // 例如主应用包含一个收集日志的sidecar容器

    // 当资源使用WithParentRelationship()方法建立父子关系，则只影响显示效果，不影响生命周期
    // 例如数据库与管理仪表板

    // Aspire使用一种异构的有向无环图（Directed Acyclic Graph，DAG）表示资源之间的关系
    // 图中不仅记录资源的依赖顺序，还记录值如何在资源之间传递，包括：配置信息、连接信息、运行时行为
    // 通常，资源引用会形成一个不允许循环的有向无环图，但Endpoint引用有特殊处理，允许有意形成循环引用（真实应用中需要的双向引用场景）

    // Aspire会区分结构化值与字面值：
    // 1.结构化值：保留值的含义，例如“这是一个服务 URL”，而不只是普通字符串
    // 2.字面值：不包含额外语义，会原样传递到不同的执行模式中
    // 在运行和发布阶段，结构化值会在可以解析时被解析，或者转换成目标平台需要的部署产物，例如环境变量和命令行参数；字面值则直接复制，不做额外解释
    // 每种结构化值类型都实现两个接口：
    // 1.IValueProvider，用于运行模式，在应用启动时解析实际运行值
    // 2.IManifestExpressionProvider，用于发布模式，将结构化表达式（例如 {pg.outputs.url}）写入部署产物
    // 这种双接口模型支持延迟求值（Deferred Evaluation）：
    // 发布时输出结构化占位符，而不是提前解析运行时值
    // 运行时则将结构化引用解析为实际值，例如 URL、端口或连接字符串
    // 核心值类型：
    // 类型                           表示内容                                    运行模式                                    发布模式
    // string                         字面字符串                                  保留原字符串                                保留原字符串
    // EndpointReference              对其他资源命名端点的引用                    解析为实际URL，例如http://localhost:5000    转换为目标平台对应的端点形式，例如 DNS 或 Ingress 配置
    // EndpointReferenceExpression    Endpoint的某个属性，例如Host、Port、Scheme  解析为实际属性值                            转换为平台特定的表示形式
    // ConnectionStringReference      对资源连接字符串的符号引用                  解析为实际连接字符串                        转换为令牌或外部化的机密信息
    // ParameterResource              外部输入、机密或配置项                      使用本地开发值或环境变量中的值              生成用于替换的占位符，例如${PARAM}
    // ReferenceExpression            包含嵌入式引用的组合字符串                  解析为格式化后的实际字符串                  保留格式字符串，以便后续替换

    // ReferenceExpression使用示例
    var api = builder.AddDotnetProject("http", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj");
    var ep = api.GetEndpoint("http");
    api.WithEnvironment("HEALTH_URL",
        ReferenceExpression.Create(
        $"https://{ep.Property(EndpointProperty.Host)}:{ep.Property(EndpointProperty.Port)}/health"
    ));
    // 发布清单中的环境变量可能会以该形式出现：HEALTH_URL=https://{api.bindings.http.host}:{api.bindings.http.port}/health
    // 运行模式下则会被解析为具体URL：HEALTH_URL=https://localhost:5000/health
    // 使用ExecutionContext的替代方式
    if (builder.ExecutionContext.IsRunMode)
    {
        api.WithEnvironment("HEALTH_URL", $"{ep.Url}/health"); // 实际值
    }
    else
    {
        api.WithEnvironment("HEALTH_URL", ReferenceExpression.Create($"{ep}/health")); // 结构化表达式
    }
    // IResourceWithConnectionString使用的模式
    static ReferenceExpression BuildConnectionString(
    EndpointReference endpoint,
    ParameterResource passwordParameter)
    {
        var host = endpoint.Property(EndpointProperty.IPV4Host);
        var port = endpoint.Property(EndpointProperty.Port);
        var pwd = passwordParameter;

        return ReferenceExpression.Create(
            $"Server={host},{port};User ID=sa;Password={pwd};TrustServerCertificate=true");
    }

    // EndpointReference是Aspire用来引用其他资源端点的基础类型，提供以下属性：
    // Url：端点的完整URL，例如http://localhost:6379
    // Host：端点的主机名或IP地址
    // Port：端口号
    // 支持Endpoint的资源应实现IResourceWithEndpoints接口，例如内置的ProjectResource、ContainerResource和ExecutableResource，例如：
    var redis = builder.AddContainer("redis", "redis")
                   .WithEndpoint(name: "tcp", targetPort: 6379);
    // 根据名称获取tcp端点的引用
    var endpoint = redis.GetEndpoint("tcp");
    // 当Aspire在运行模式下解析了Endpoint的实际运行值时，例如Host、Port和Url，就表示该Endpoint已经分配
    // 分配过程发生在应用启动期间，以确保端点在本地开发时可以使用
    // 在发布模式下，Endpoint不会被分配具体的运行时值，而是以清单表达式或绑定占位符的形式表示，例如：{redis.bindings.tcp.host}:{redis.bindings.tcp.port}
    // 可以使用EndpointReference的IsAllocated 属性，检查端点是否已经分配，然后再访问实际运行时值
    var isAllocated = endpoint.IsAllocated;
    // Endpoint的解析发生在DistributedApplication的启动过程中
    // 如果要安全地访问Url、Host或Port等属性，就必须等到端点完成分配
    // Aspire提供了事件API，例如AfterEndpointsAllocatedEvent，用于在端点分配完成后执行代码
    builder.Eventing.Subscribe<AfterEndpointsAllocatedEvent>(
    (@event, cancellationToken) =>
    {
        Console.WriteLine($"Endpoint allocated: {endpoint.IsAllocated}");
        Console.WriteLine($"Resolved Url: {endpoint.Url}");
        return Task.CompletedTask;
    });
    Console.WriteLine($"IsAllocated: {endpoint.IsAllocated}");
    try
    {
        Console.WriteLine($"Url: {endpoint.Url}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error accessing Url: {ex.Message}");
    }
    // 运行模式下，输出可能如下：
    // IsAllocated: True
    // Resolved Url: http://localhost:6379
    // 发布模式下，端点没有本地运行时分配的具体值，因此访问Url可能抛出异常：
    // IsAllocated: False
    // Error accessing Url: Endpoint has not been allocated.
    // WithEnvironment中接受回调的重载，会在端点分配完成后执行回调，因此适合在该回调中读取实际Endpoint值
    // Aspire允许一个资源引用另一个资源的Endpoint，以便正确配置服务之间的连接和依赖关系
    // 使用WithReference()将一个Endpoint引用传递给目标资源
    api.WithReference(redis.GetEndpoint("tcp"));
    // 使用WithEnvironment()引用Endpoint，运行模式下，将引用解析为实际URL或属性值；发布模式下，将引用转换为适合目标平台的清单表达式或部署配置
    api.WithEnvironment("RedisUrl", redis.GetEndpoint("tcp"));
    // EndpointReferenceExpression允许引用Endpoint的特定属性，而不仅仅是完整URL，例如：
    // 1.EndpointProperty.Host
    // 2.EndpointProperty.Port
    // 3.EndpointProperty.Scheme
    // 4.EndpointProperty.IPV4Host
    // ValueProviderContext可以用于明确指定结构化值的解析上下文
    // 1.LocalhostNetwork：解析为基于localhost的URL
    // 2.PublicInternet：解析为外部可访问的URL
    // 3.DefaultAspireContainerNetwork：将终结点解析为可从默认Aspire容器网络访问
    var url = await endpoint.GetValueAsync(new ValueProviderContext
    {
        Network = KnownNetworkIdentifiers.DefaultAspireContainerNetwork
    });
    // 跨上下文通信示例，基于上下文正确解析URL：
    var keycloak = builder.AddContainer("keycloak", "keycloak/keycloak");
    var grafana = builder.AddContainer("grafana", "grafana/grafana");
    api.WithEnvironment(async ctx =>
    {
        var keyCloakEndpoint = keycloak.GetEndpoint("http");
        var grafanaEndpoint = grafana.GetEndpoint("http");

        ctx.EnvironmentVariables["Grafana__Url"] = grafanaEndpoint;

        if (ctx.ExecutionContext.IsRunMode)
        {
            // Resolve from container network perspective
            var keycloakUrl = await keyCloakEndpoint.GetValueAsync(new ValueProviderContext
            {
                Network = KnownNetworkIdentifiers.DefaultAspireContainerNetwork
            });

            ctx.EnvironmentVariables["Keycloak__AuthServerUrl"] = keycloakUrl ?? string.Empty;
        }
        else
        {
            // In publish mode let the endpoint resolver handle the URL
            ctx.EnvironmentVariables["Keycloak__AuthServerUrl"] = keyCloakEndpoint;
        }
    });
}

// Architecture and internals - Resource API patterns
{
    // Aspire使用Fluent扩展方法，将资源的数据模型与行为分离：
    // 1.资源类：只定义构造函数和属性
    // 2.扩展方法：负责资源的创建、配置以及运行时连接与设置

    // 使用AddX()添加资源，执行以下步骤：
    // 1.验证输入参数，包括builder、name以及必需的参数
    // 2.实例化仅包含数据的资源对象：new TResource(...)
    // 3.使用builder.AddResource(resource)将资源注册到应用程序模型中
    // 4.可选地配置端点、健康检查、容器设置、环境变量、命令行参数以及事件订阅
    // 方法签名模式：
    // public static IResourceBuilder<TResource> AddX(
    //     this IDistributedApplicationBuilder builder,
    //     [ResourceName] string name,
    //     /* optional parameters */)
    // {
    //     // 1. Validate inputs
    //     // 2. Instantiate resource
    //     // 3. builder.AddResource(resource)
    //     // 4. Optional wiring:
    //     //    .WithEndpoint(...)// 端点
    //     //    .WithHealthCheck(...)// 健康检查
    //     //    .WithImage(...)// 容器镜像与镜像仓库
    //     //    .WithEnvironment(...)// 环境变量
    //     //    .WithArgs(...)// 入口点与参数
    //     //    Eventing.Subscribe<...>(...)// 事件订阅
    // }

    // 使用WithX(...)配置资源
    // 方法签名模式：
    // public static IResourceBuilder<TResource> WithX(
    //     this IResourceBuilder<TResource> builder,
    //     FooOptions options) =>
    //     builder.WithAnnotation(new FooAnnotation(options));
    // 注解（Annotations）是实现了IResourceAnnotation的公共元数据类型，需要查询时，可以通过TryGetLastAnnotation<T>()获取指定类型的注解

    // 自定义值对象可以延迟计算值，并让框架发现资源之间的依赖关系
    // 在Aspire中，某些值并不是在定义时就立即转换成最终字符串，而是可以在运行时解析，或者在发布应用时转换为清单中的结构化表达式
    // 核心接口：
    // 1.IValueProvider：适用于运行时，在运行期间解析实际值
    // 2.IManifestExpressionProvider：适用于发布时，在清单中生成结构化表达式
    // 3.IExpressionValue：适用于运行时与发布时，标记一个值对象，使其能够用于接受表达式值的API
    // 4.IValueWithReferences：适用于运行时与发布时，声明对其他资源的依赖关系
    // 实现自定义结构化值类型时，遵循以下规则：
    // 1.对所有结构化值类型实现IValueProvider和IManifestExpressionProvider
    // 2.如果希望结构化值类型能够用于WithEnvironment(...)等API，则实现IExpressionValue
    // 3.只有当类型内部持有资源引用时，才需要实现IValueWithReferences
}

// Architecture and internals - Resource publishing
{
    // Aspire提供资源清单（Resource Manifest）发布机制，资源会被序列化为JSON格式，供部署工具使用
    // 自定义资源如果需要向JSON清单写入条目，需要完成以下操作：
    // 1.在构造函数中使用ManifestPublishingCallbackAnnotation注册回调
    // 2.实现回调方法，通过ManifestPublishingContext.Writer写入JSON
    // 3.对结构化字段使用值对象（IManifestExpressionProvider）
    // 具体示例看AzureBicepResource类
    // 如果资源不需要包含在发布清单中，可以在IResourceBuilder<T>上调用扩展方法ExcludeFromManifest，被排除的资源在生成发布产物时则会被忽略处理

    // 关键约定：
    // 1.资源类只包含数据，原因：将数据模型与行为分离
    // 2.使用*BuilderExtensions类，原因：将同一集成所需的API方法集中组织
    // 3.使用公共注解，原因：支持在运行时动态添加或移除注解
    // 4.使用[ResourceName]特性，原因：在编译时验证资源名称是否合法
    // 5.保留参数和值对象，原因：确保密钥、输出值等能够延迟求值
}

// Architecture and internals - Resource examples
{
    // 添加和配置资源的常见模式
    // 包含两个示例：
    // 1.派生自容器资源的Redis自定义资源
    // 2.完全自定义的Talking Clock（语音时钟）资源
    // 详见官网
}

// Non - local dev environments
// Dev containers
{
    // 在Visual Studio Code中使用Dev Containers扩展使用Aspire
    // 详见官网
}

// GitHub Codespaces
{
    // 在Hub Codespaces中使用Aspire
    // 详见官网
}

// Deployment
// Aspire Deployment - Deploy with Aspire
{
    // Aspire的部署采用流水线（Pipeline）模型
    // 只需在AppHost中添加一个部署目标（Deployment Target），Aspire就会获得该目标所需的部署步骤
    // Aspire提供了三个主要命令用于进入部署流水线：
    // 1.aspire publish：生成特定目标所需的部署产物，保留尚未解析的参数
    // 2.aspire deploy：生成部署产物、解析参数并直接执行部署（不会使用aspire publish生成的部署文件，它们是两个独立的操作）
    // 3.aspire do <step>：执行指定的流水线步骤及其依赖步骤
    // 这三个命令是进入同一套部署流水线的不同入口，适用于不同的部署场景

    // Aspire的部署行为并非独立于AppHost存在，而是由应用模型中的资源提供
    // 任何资源都可以向部署流水线贡献步骤，但最常见的方式是添加部署目标资源，例如：Docker Compose、Kubernetes、Azure环境
    // 一般只需开发者添加相应的Hosting Integration（托管集成）包，然后在AppHost中添加相应的目标资源，就可以使用该部署目标

    // 在Aspire中，资源不仅用于描述应用中的服务、数据库和容器，还可以向部署流水线添加步骤
    // 例如，Docker Compose环境资源可以提供生成和部署Docker Compose所需的步骤
    var dockerComposeEnv = builder.AddDockerComposeEnvironment("env");

    // 计算环境（Compute Environment）是一种表示部署目标的资源，负责为兼容的计算资源提供相应的部署步骤，例如：项目（Projects）、容器（Containers）、可执行程序（Executables）
    // 计算环境主要指定这个资源应该部署到哪里，默认情况兼容的计算资源会自动关联到匹配的计算环境
    // 如果AppHost中存在多个匹配的计算环境，则需要显式指定资源应该部署到哪个计算环境
    // 例如，一个AppHost可以同时包含Kubernetes和Azure Container Apps两种部署目标，开发者可以根据需要，将不同的计算资源绑定到不同目标
    // 这种机制支持混合部署（Hybrid Deployment），因此开发者只需维护一份应用拓扑，就可以为不同的部署目标生成对应的部署产物
    builder.AddRedis("cache").WithComputeEnvironment(dockerComposeEnv);// 显式指定资源部署到Docker Compose

    // 参数是部署流水线需要从AppHost外部获取的值，常见的参数包括：密钥（Secrets）、连接信息、镜像名称、容器镜像仓库配置
    // 在不同的部署入口中，参数的处理方式有所不同：
    // 1.Publish流程：将参数需求保留在生成的部署产物中，供后续工具或人工提供
    // 2.Deploy流程：Aspire在生成和应用部署时，直接解析所需参数
    var apiKey = builder.AddParameter("apiKey", secret: true);
    builder.AddDotnetProject("api", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithEnvironment("API_KEY", apiKey);
    // apiKey：AppHost中定义的Aspire参数名称
    // API_KEY：部署后的应用程序接收的环境变量名称
    // Parameters__apiKey：在流水线运行时，可以用于向AppHost提供参数值的环境变量
    // APIKEY：Docker Compose发布时生成的占位符名称，用于.env文件及Compose配置中的变量引用
    // 当Docker Compose目标生成部署产物时，Aspire会将参数需求保留在生成的文件中，例如，生成的docker-compose.yaml可能如下：
    // services:
    //   api:
    //     image: '${API_IMAGE}'
    //     environment:
    //       API_KEY: '${APIKEY}'
    // 同时还会生成.env文件：
    // # Parameter apiKey
    // APIKEY =

    // Aspire环境用于标识当前流水线运行的上下文，例如Development、Staging、Production
    // 可以在执行Aspire CLI命令时，通过--environment参数指定环境，例如：
    // 1.aspire publish --environment staging
    // 2.aspire deploy --environment production
    // 3.aspire do publish --environment staging
    // 通过这些方式可以让同一个AppHost根据不同的环境执行不同的流水线行为

    // 内置部署目标集成的能力如下：
    // 集成包                               部署目标                            Publish   Deploy    说明
    // Aspire.Hosting.Docker                Docker/Docker Compose               支持      支持      生成Docker Compose文件，可以结合自定义脚本或其他工具使用
    // Aspire.Hosting.Kubernetes            Kubernetes                          支持      支持      通过当前kubectl上下文部署到任意Kubernetes集群
    // Aspire.Hosting.Azure.Kubernetes      Azure Kubernetes Service（AKS）     支持      支持      支持完整的AKS资源配置及通过aspire deploy部署
    // Aspire.Hosting.Azure.AppContainers   Azure Container Apps                支持      支持      支持完整的发布和部署流程，可以通过aspire deploy执行
    // Aspire.Hosting.Azure.AppService      Azure App Service                   支持      支持      支持完整的发布和部署流程，可以通过aspire deploy执行
    // 注意：Deploy能力取决于具体的部署目标，如果部署目标不支持Deploy，可以使用Publish生成目标产物，再通过外部工具应用这些产物
    // 例如，可以生成Kubernetes YAML文件再由kubectl或其他Kubernetes部署工具执行部署
}

// Environments
{
    // 当运行或部署Aspire应用程序时，环境（Environment）决定了AppHost如何配置资源、使用哪些参数值，以及如何组织部署
    // 通过环境机制，同一个AppHost可以适配不同的部署环境，例如Development（开发）、Staging（预发布）和 Production（生产）
    // Aspire环境不仅可以使用预定义的名称，还支持任意自定义名称

    // Aspire环境是一个由AppHost接收的命名值，例如Development、Staging、Production（环境名称不区分大小写）
    // 环境名称在整个系统中主要经历三个阶段：
    // 1.输入环境名称：将环境传递给AppHost，部署相关命令，例如aspire deploy、aspire publish等都支持--environment参数指定环境
    // 2.AppHost读取并处理环境
    // 3.配置下游服务：AppHost可以根据需要，显式地为子资源设置框架专用的环境变量，例如DOTNET_ENVIRONMENT、NODE_ENV等
    // 注意：Aspire环境属于AppHost的概念，并不会自动传递给子服务

    // Aspire支持在本地开发和部署过程中指定环境
    // 本地开发：aspire run面向开发场景，默认会让AppHost在开发环境下运行，可以改用aspire start，并通过--environment指定环境名称
    // 部署场景：部署相关命令，例如aspire publish、aspire deploy 和 aspire do，默认使用Production环境，开通过--environment指定环境名称
    // 环境名称只是任意字符串，并不意味着Development一定对应Run Mode，或者Production一定对应Publish Mode

    // 判断当前环境
    // 检查特定环境
    var isDevelopment = builder.Environment.IsDevelopment();
    builder.Environment.IsStaging();
    builder.Environment.IsProduction();
    // 检查自定义环境名称
    builder.Environment.IsEnvironment("Testing");
    // 应用场景示例
    builder.AddDotnetProject("api", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", isDevelopment ? "Development" : "Production");
    // 可使用.NET配置系统自动加载appsettings.{environment}.json配置文件机制，为不同环境设置不同参数默认值

    // 如果需要根据本地运行模式和部署模式使用不同的实现，应该使用执行上下文，而不是环境名称
    var isRunMode = builder.ExecutionContext.IsRunMode;
}

// Pipeline model - Overview
{
    // 在Aspire的AppHost中组合分布式应用时，不仅在定义本地开发和编排的服务，同时也定义了应用的基础部署，这确保了从开发到生产环境，应用架构始终保持一致
    // Aspire使用基于流水线的部署系统，支持可扩展、可组合的部署工作流
    // 基于流水线的部署是Aspire 13中的实验性功能，后续再开展研究
}

// Pipeline model - Custom deployment pipelines
{
    // 基于流水线的部署是Aspire 13中的实验性功能，后续再开展研究
}

// Pipeline model - Deployment state caching
{
    // 基于流水线的部署是Aspire 13中的实验性功能，后续再开展研究
}

// CI/CD - Overview
{
    // 基于流水线的部署是Aspire 13中的实验性功能，后续再开展研究
}

// CI/CD - Example app lifecycle workflow
{
    // 基于流水线的部署是Aspire 13中的实验性功能，后续再开展研究
}

// JavaScript apps
{
    // JS项目相关，后续再开展研究
}

// Docker Compose
{
    // Docker Compose是Aspire支持的一种部署目标，在AppHost添加Docker Compose环境后，Aspire会根据应用程序模型生成Docker Compose文件、环境配置以及容器镜像
    // Aspire的Docker Compose部署支持Docker和Podman两种容器运行时
    // 在部署时，Aspire会并行探测Docker和Podman，并按照以下优先级选择运行时：
    // 1.优先选择正在运行的运行时
    // 2.如果两者都在运行，则优先选择Docker
    // 3.缓存检测结果
    // 如果想查看Aspire检测到哪个运行时，以及原因，可以运行aspire doctor
    // 如果需要强制指定，可以通过设置环境变量，例如：ASPIRE_CONTAINER_RUNTIME=podman

    // 当使用的运行时是Podman时，Aspire会使用podman-compose（或者Podman的Docker Compose v2 provider）执行compose up和compose down操作，服务发现则通过以下命令实现：podman ps --filter label=...

    // 要使用Docker Compose进行部署，需要在AppHost中添加一个Docker Compose环境资源
    builder.AddDockerComposeEnvironment("env");

    // Aspire为Docker Compose提供了渐进式部署工作流，可以将发布、环境准备和部署拆分为多个独立步骤，也可以一次性完成整个流程
    // 1.发布应用程序
    // 只生成Docker Compose文件和相关产物，而不构建容器镜像，可以使用aspire publish命令
    // 会根据AppHost生成docker-compose.yaml文件
    // 生成一个.env文件，其中包含预期的参数，但参数值尚未填写
    // 将所有产物输出到aspire-output目录
    // 2.准备环境配置
    // 如果需要准备特定环境的配置并构建容器镜像，可以使用aspire do prepare-{resource-name}命令，其中{resource-name}是Docker Compose环境资源的名称，例如，假设Docker Compose环境资源名称为compose：aspire do prepare-compose --environment production
    // 会根据AppHost生成docker-compose.yaml文件
    // 生成包含已填充参数值的环境专属.env文件
    // 构建容器镜像
    // 将所有产物输出到aspire-output目录
    // 3.部署到Docker Compose
    // 通过一个命令完成完整的部署工作流，可以使用aspire deploy
    // 会根据AppHost生成docker-compose.yaml文件
    // 生成包含已填充参数值的环境专属.env文件
    // 构建容器镜像
    // 将所有产物输出到aspire-output目录
    // 使用生成的文件执行命令：docker compose up -d --remove-orphans
    // 其中-d表示在后台运行容器，--remove-orphans表示移除Compose配置中已不存在的服务所对应的容

    // 如果想停止并移除正在运行的Docker Compose部署，可以使用命令：aspire destroy
    // 命令会停止并删除由Docker Compose部署创建的所有容器、网络和卷

    // 可以使用--environment参数，将同一个应用程序部署到不同环境，例如aspire deploy --environment staging

    // 当执行发布或部署操作时，Aspire会在aspire-output目录中生成以下产物：docker-compose.yaml、.env、.env.{environment}、Dockerfile（每个资源一个）

    builder.AddDockerComposeEnvironment("env")
        // 向生成的.env文件添加自定义环境变量，或者修改环境变量捕获方式
        .ConfigureEnvFile(env =>
        {
            env["CUSTOM_VAR"] = new CapturedEnvironmentVariable
            {
                Name = "CUSTOM_VAR",
                DefaultValue = "my-value"
            };
        })
        // 在Aspire将生成的Docker Compose模型写入磁盘之前对其进行自定义
        .ConfigureComposeFile(composeFile =>
        {
            composeFile.Name = "my-app";
            var api = composeFile.Services["api"];// 将生成的Compose项目名称设置为my-app
            api.PullPolicy = "always";// 将api服务的镜像拉取策略设置为always
        });

    // 自定义某个资源生成的Docker Compose服务
    var containerName = builder.AddParameter("container-name");
    builder.AddContainer("cache", "redis", "latest")
        .PublishAsDockerComposeService((resource, service) =>//resource：Docker Compose服务资源，service：生成的服务对象，通过这两个对象，可以修改标签、重启策略、容器名称以及其他Docker Compose服务设置
        {
            // 如果某个值需要作为Compose环境变量占位符写入生成的YAML和.env 文件，可以使用AsEnvironmentPlaceholder
            service.ContainerName = containerName.AsEnvironmentPlaceholder(resource);
            service.Labels.Add("com.example.team", "backend");
            service.Restart = "unless-stopped";
        });

    // 当一个Docker Compose服务需要访问另一个服务的端点时，可以使用GetHostAddressExpression获取它应该使用的主机名
    // 在Docker Compose部署中，该表达式会解析为生成的服务名称，也就是该服务在Compose网络中的名称
#pragma warning disable ASPIRECOMPUTE002
    var compose = builder.AddDockerComposeEnvironment("env");
    var api = builder.AddContainer("api", "nginx", "alpine")
        .WithHttpEndpoint(name: "http", targetPort: 80);
    var apiHost = compose.Resource.GetHostAddressExpression(api.GetEndpoint("http"));
#pragma warning restore ASPIRECOMPUTE002

    // 可以使用WithImagePullPolicy扩展方法为容器资源设置镜像拉取策略
    // 当资源发布到Docker Compose环境时，ImagePullPolicy会自动映射为Docker Compose中的pull_policy字段
    builder.AddContainer("mycontainer", "myimage:latest")
        .WithImagePullPolicy(ImagePullPolicy.Always);

    // 部署容器时，可以自定义容器镜像的名称、标签，以及将镜像推送到镜像仓库的方式
    // 使用WithRemoteImageName和WithRemoteImageTag自定义镜像引用
#pragma warning disable ASPIREPIPELINES003
    builder.AddDotnetProject("api", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithRemoteImageName("myorg/myapi")// 远程镜像名称设置为myorg/myapi
        .WithRemoteImageTag("v1.0.0");// 远程镜像标签设置为v1.0.0

    // 可以使用WithImagePushOptions注册回调，动态配置镜像推送选项
    // 同一个资源可以注册多个回调，这些回调会按照注册顺序依次执行
    builder.AddDotnetProject("api", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithImagePushOptions(context =>
        {
            var imageName = context.Resource.Name.ToLowerInvariant();
            context.Options.RemoteImageName = $"myorg/{imageName}";
            var version =
                Environment.GetEnvironmentVariable("APP_VERSION")
                ?? "latest";
            context.Options.RemoteImageTag = version;
        });
#pragma warning restore ASPIREPIPELINES003

    // 可以使用AddContainerRegistry方法定义一个容器镜像仓库，再使用WithContainerRegistry将资源关联到该仓库
#pragma warning disable ASPIRECOMPUTE003
    var registry = builder.AddContainerRegistry(
        "ghcr",                              // 仓库名称
        "ghcr.io",                           // 仓库地址
        "your-github-username/your-repo"     // 仓库路径
    );
    builder.AddDotnetProject("api", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj").WithContainerRegistry(registry);

    // 在CI/CD中可以通过环境变量灵活配置参数
    var registryEndpoint = builder.AddParameterFromConfiguration("registryEndpoint", "REGISTRY_ENDPOINT");
    var registryRepository = builder.AddParameterFromConfiguration("registryRepository", "REGISTRY_REPOSITORY");
    var registry2 = builder.AddContainerRegistry("my-registry", registryEndpoint, registryRepository);
#pragma warning restore ASPIRECOMPUTE003

    // 配置好容器镜像仓库后，可以使用aspire do push命令构建并推送容器镜像
    // 1.为所有配置了容器镜像仓库的资源构建容器镜像
    // 2.根据相应的镜像仓库路径为镜像打标签
    // 3.将镜像推送到指定的镜像仓库
    // 执行该命令前，需要先完成容器镜像仓库的身份验证，例如使用GitHub Container Registry（GHCR）时，可以通过以下命令登录：
    // echo $GITHUB_TOKEN | docker login ghcr.io -u your-github-username --password-stdin

    // GitHub Actions示例，演示如何构建容器镜像，并将其推送到GitHub Container Registry（GHCR）（文件路径：.github/workflows/build-and-push.yml）：
    // name: Build and Push Images
    // on:
    //   push:
    //     branches: [main]
    // jobs:
    //   build-and-push:
    //     runs-on: ubuntu-latest
    //     permissions:
    //       contents: read
    //       packages: write
    //     steps:
    //       - uses: actions/checkout@v4
    //       - name: Setup .NET
    //         uses: actions/setup-dotnet@v4
    //         with:
    //           dotnet-version: '10.0.x'
    //       - name: Install Aspire CLI
    //         run: |
    //           curl -sSL https://aspire.dev/install.sh | bash
    //           echo "$HOME/.aspire/bin" >> $GITHUB_PATH
    //       - name: Output Aspire CLI version
    //         run: aspire --version
    //       - name: Log in to GitHub Container Registry
    //         uses: docker/login-action@v3
    //         with:
    //           registry: ghcr.io
    //           username: ${{ github.actor }}
    //           password: ${{ secrets.GITHUB_TOKEN }}
    //       - name: Build and push images
    //         env:
    //           REGISTRY_ENDPOINT: ghcr.io
    //           REGISTRY_REPOSITORY: ${{ github.repository }}
    //         run: aspire do push
    // 工作流流程：
    // 1.检出代码
    // 2.安装并配置.NET
    // 3.安装Aspire CLI
    // 4.输出Aspire CLI的版本
    // 5.使用GitHub Actions内置的GITHUB_TOKEN登录GHCR
    // 6.通过aspire do push构建并推送容器镜像
}

// Radius
{
    // 未用到，暂不研究
}

// Kubernetes - Overview
{
    // Aspire支持将应用程序部署到Kubernetes
    // Aspire会根据AppHost中配置的Kubernetes部署环境，确定每个计算资源（Compute Resource）应如何映射为Kubernetes对象，根据部署目标，生成Helm Chart，或者自动创建所需的基础设施
    // 目前支持两种Kubernetes部署目标：
    // 1.Kubernetes：
    // aspire publish：根据AppHost应用模型生成Helm Chart，开发者可以使用Helm或CI/CD流水线将其部署到集群
    // aspire deploy：使用当前kubectl上下文，通过helm install部署
    // 2.Azure Kubernetes Service（AKS）：
    // aspire publish：根据AppHost应用模型生成Helm Chart和Bicep基础设施模板
    // aspire deploy：自动创建Azure资源，并通过单条命令完成部署

    // 前置条件：
    // 1.已安装Aspire CLI
    // 2.已安装kubectl，并位于系统PATH环境变量中，已配置好Kubernetes集群上下文
    // 3.已安装Helm4.2.0或以上版本，并位于系统PATH环境变量中

    // 资源映射：
    // Aspire资源                             Kubernetes资源
    // Project资源                            Deployment或StatefulSet
    // Container资源                          Deployment或StatefulSet
    // 连接字符串（Connection strings）       ConfigMap和Secret
    // 环境变量（Environment variables）      ConfigMap和Secret
    // 端点（Endpoints）                      Service
    // 卷（Volumes）                          PersistentVolume和PersistentVolumeClaim
}

// Kubernetes - Kubernetes clusters
{
    // 将Kubernetes Hosting Integration添加到AppHost，并配置Kubernetes环境
    // 可以使用Aspire CLI添加Kubernetes集成：aspire add kubernetes，会将Aspire.Hosting.Kubernetes集成添加到AppHost项目中
    var k8s = builder.AddKubernetesEnvironment("k8s");

    // 与AKS这类托管部署目标不同，普通Kubernetes集群需要知道使用哪个容器镜像仓库来获取应用程序镜像
    // 如果没有配置镜像仓库，Aspire就无法让集群节点访问在本地构建的容器镜像
    // 因此需要提供一个容器镜像仓库，并满足本地机器（推送镜像）和Kubernetes集群节点（拉取镜像）都能够访问
#pragma warning disable ASPIRECOMPUTE003
    var registry = builder.AddContainerRegistry("registry", "myregistry.example.com:5000");
    k8s.WithContainerRegistry(registry);
#pragma warning restore ASPIRECOMPUTE003
    // 执行aspire deploy时，Aspire会构建容器镜像，将镜像推送到配置的仓库，并配置Helm Chart，使其从该仓库拉取镜像

    // 生成Kubernetes部署产物而不进行部署，可以使用aspire publish命令，例如将产物输出到k8s-artifacts目录：aspire publish -o k8s-artifacts
    // 生成的目录结构如下：
    // k8s-artifacts/
    // ├── Chart.yaml
    // ├── values.yaml
    // └── templates/
    //     └── <resource>/
    //         ├── deployment.yaml
    //         ├── service.yaml
    //         └── config.yaml
    // Chart.yaml：Helm Chart的元数据，例如名称和版本
    // values.yaml：Helm Chart的可配置参数
    // templates/：Helm模板目录
    // deployment.yaml：定义Deployment或StatefulSet
    // service.yaml：定义用于网络通信的Kubernetes Service
    // config.yaml：定义应用程序配置数据，例如ConfigMap
    // 发布器会根据应用程序模型生成以下Kubernetes资源：
    // 1.Deployment或StatefulSet：用于部署应用程序服务
    // 2.Service：用于实现资源之间的网络通信
    // 3.ConfigMap：用于存储应用程序配置、连接字符串和环境变量
    // 生成这些产物后，可以使用helm、kubectl或现有的GitOps工作流进行部署

    // 直接部署到当前Kubernetes集群，可以使用aspire deploy 命令，Aspire会完成以下操作：
    // 1.构建容器镜像
    // 2.生成Helm Chart
    // 3.使用当前kubectl配置的集群上下文，并通过helm install部署应用程序到Kubernetes集群
    // 可使用命令kubectl config current-context查询kubectl使用的集群上下文
    // 对于后续的部署，aspire deploy会自动升级现有的Helm Release，无需重新install
}

// Kubernetes - Azure Kubernetes Service (AKS)
{
    // 未用到，暂不研究
}

// Kubernetes - External Helm charts
{
    // Aspire支持在Kubernetes部署过程中安装已有的Helm Chart，例如cert-manager、NGINX Ingress Controller、监控工具和其他第三方Kubernetes组件
    // 这些外部Helm Chart会作为Aspire部署流程的一部分进行安装
    // Aspire会先部署应用程序自身生成的Helm Chart，然后通过AddHelmChart注册的每个外部Chart执行helm upgrade --install

    // AddHelmChart注册的外部Helm Chart会作为一个部署后的Pipeline Step（post-deploy pipeline step）执行，顺序如下：
    // 1.Aspire生成并部署应用程序自己的Helm Chart：helm-deploy-{environment}
    // 2.对每一个通过AddHelmChart注册的外部Chart执行：helm upgrade --install，对应的Pipeline Step类似：helm-install-{name}

    var k8s = builder.AddKubernetesEnvironment("k8s");
    k8s.AddHelmChart(
        // Chart名称，同时作为Aspire资源名称，默认情况下也作为Helm Release名称
        "cert-manager",
        // Chart引用，支持以下几种形式：
        // 1.OCI URL，例如：oci://quay.io/jetstack/charts/cert-manager
        // 2.HTTP(S) URL，例如：https://charts.example.com/chart-1.0.0.tgz
        // 3.本地路径：./charts/my-chart
        // 4..tgz文件：my-chart-1.0.0.tgz
        // 5.Repository-qualified name：stable/nginx-ingress
        "oci://quay.io/jetstack/charts/cert-manager",
        // Chart版本，传递Chart仓库所要求的版本字符串：1.17.0或者v1.18.2
        "1.17.0"
    )
    // 设置Helm Values，这些值最终会转换成Helm命令中的--set key=value
    // 其中的key支持：
    // 1.点号表示法（dot-notation），例如：config.enableGatewayAPI
    // 2.数组索引，例如：args[0]
    .WithHelmValue("crds.enabled", "true")
    .WithHelmValue("config.enableGatewayAPI", "true");
    // 最终效果相当于：
    // helm upgrade --install \
    // cert-manager \
    // oci://quay.io/jetstack/charts/cert-manager \
    // --version 1.17.0 \
    // --set crds.enabled=true \
    // --set config.enableGatewayAPI=true

    // 默认情况下，Aspire会使用Helm Chart资源名称作为Kubernetes Namespace和Helm Release Name
    k8s.AddHelmChart("ingress-nginx", "oci://ghcr.io/nginx/helm/nginx-ingress", "2.0.0")
        // 自定义Kubernetes Namespace，必须符合Kubernetes的RFC 1123 DNS Label规则：
        // 1.只能使用小写字母
        // 2.可以使用数字
        // 3.可以使用连字符-
        // 4.最长63个字符
        .WithNamespace("ingress-nginx")
        // 自定义Helm Release Name，必须符合Helm的命名规则：
        // 1.使用DNS Label格式
        // 2.最长53个字符
        .WithReleaseName("ingress-nginx")
        // 默认情况下，外部Helm Chart不会随着aspire destroy一起卸载，可以显式启用
        .WithDestroy();
}

// Kubernetes - Persistent volumes
{
    // 在Kubernetes环境中，可以使用AddPersistentVolume定义一个PVC（PersistentVolumeClaim），然后通过fluent API配置它的StorageClass、容量、访问模式以及annotations，最后将这个持久化卷绑定到一个或多个工作负载
    var k8s = builder.AddKubernetesEnvironment("k8s");
    var pgData = k8s.AddPersistentVolume("pg-data")
        // 指定PVC的spec.storageClassName（如果不指定，Kubernetes集群默认的StorageClass会负责提供底层磁盘）
        .WithStorageClass("managed-csi")
        // 指定存储容量spec.resources.requests.storage
        .WithCapacity("20Gi")
#pragma warning disable ASPIRECOMPUTE002
        // 指定spec.accessModes，可以多次调用以声明多个访问模式（如果不指定，会使用环境默认的存储大小和读写策略）
        // ReadWriteOnce：由单个节点以读写方式挂载（对于基于块存储的数据库，这是最常见的模式）
        // ReadOnlyMany：同时由多个节点以只读方式挂载
        // ReadWriteMany：同时由多个节点以读写方式挂载（通常用于共享文件存储，例如Azure Files或NFS）
        // ReadWriteOncePod：由单个Pod以读写方式挂载
        .WithAccessMode(PersistentVolumeAccessMode.ReadWriteOnce)
#pragma warning restore ASPIRECOMPUTE002
        // 向PVC的metadata.annotations添加键值对
        .WithVolumeAnnotation("disk.csi.azure.com/skuName", "Premium_LRS");
    // 在发布时，这个volume会被渲染生成Helm Chart中的v1.PersistentVolumeClaim
    // 和Ingress、Gateway资源类似，volume定义后可以从不同的工作负载中引用它
    // 确保Kubernetes集群中存在StorageClass（一般的托管Kubernetes集群都会提供一个默认StorageClass）

    // 定义PVC后，需要将其绑定到实际需要挂载它的workload，有两种方式：
    // 1.按名称绑定（workload已经声明了一个volume）：
    builder.AddDotnetProject("api1", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithVolume("data", "/usr/data", env: "DATA_PATH")
        .WithPersistentVolume(pgData);
    // PostgreSQL提供了WithDataVolume()
    builder.AddPostgres("pg")
        .WithDataVolume("pg-data")
        .WithPersistentVolume(pgData);
    // 2.使用挂载路径绑定（workload没有声明volume）：
    builder.AddDotnetProject("api2", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithPersistentVolume(pgData, "/srv/media");

    // 绑定了PVC的workload，在生成Kubernetes资源时会被渲染成StatefulSet而非Deployment

    // Kubernetes的Access Mode控制的是volume如何被attach和mount，并不会赋予容器中的Linux进程对挂载文件系统的写权限
    // 新创建的volume通常属于root:root，如果workload使用非root用户运行，写入数据时可能失败
    // 为避免这个问题，WithPersistentVolume()会自动为workload添加以下Pod Security Context：
    // securityContext:
    //   fsGroup: 2000
    //   fsGroupChangePolicy: OnRootMismatch
    // fsGroup会向Pod中运行的进程添加一个supplementary group，对于支持该功能的volume类型，会指示Kubernetes或CSI driver，让挂载的volume对这个group可访问
    // OnRootMismatch可以避免在volume已经具有预期group时，再进行一次不必要的递归ownership修改
    // 可以通过PublishAsKubernetesService()覆盖这个配置
    builder.AddDotnetProject("api3", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj")
        .WithPersistentVolume(pgData)
        .PublishAsKubernetesService(resource =>
        {
            var statefulSet = (StatefulSet)resource.Workload!;
            var podSpec = statefulSet.Spec.Template.Spec;

            podSpec.SecurityContext ??= new();
            podSpec.SecurityContext.FsGroup = 3000;// 覆盖默认fsGroup配置

            // 完全删除Aspire自动生成的Pod Security Context
            statefulSet.Spec.Template.Spec.SecurityContext = null;
        });

    // 如果workload中的volume没有绑定到KubernetesPersistentVolumeResource，则会使用Kubernetes environment默认的storage type

    // 绑定PVC后生成的资源会包含一个StatefulSet和对应的PVC，例如：
    // StatefulSet：
    // apiVersion: "apps/v1"
    // kind: "StatefulSet"
    // metadata:
    //   name: "service-statefulset"
    // spec:
    //   template:
    //     spec:
    //       containers:
    //         - image: "nginx:latest"
    //           name: "service"
    //           volumeMounts:
    //             - name: "data"
    //               mountPath: "/var/lib/data"
    //       volumes:
    //         - name: "data"
    //           persistentVolumeClaim:
    //             claimName: "data"
    //       securityContext:
    //         fsGroup: 2000
    //         fsGroupChangePolicy: "OnRootMismatch"
    //   replicas: 1
    // PersistentVolumeClaim：
    // apiVersion: "v1"
    // kind: "PersistentVolumeClaim"
    // metadata:
    //   name: "data"
    //   annotations:
    //     volume.beta.kubernetes.io/storage-provisioner: "disk.csi.azure.com"
    // spec:
    //   storageClassName: "managed-csi"
    //   accessModes:
    //     - "ReadWriteOnce"
    //   resources:
    //     requests:
    //       storage: "20Gi"
}

// Kubernetes - Ingress & Gateway API
{
    // Aspire提供了原生API，可以直接在AppHost中定义Ingress和Gateway API资源，并在生成Helm Chart时自动生成相应的Kubernetes YAML配置
    // Kubernetes推荐使用Gateway API代替Ingress
    // 区别如下：
    // 对比项      Ingress                             Gateway API
    // 成熟度      传统方案，自Kubernetes1.19起稳定    现在方案，自Kubernetes1.27起达到GA（正式可用）
    // 资源模型    单一的Ingress资源                   三层结构：GatewayClass->Gateway->HTTPRoute
    // 协议支持    仅HTTP/HTTPS                        HTTP、HTTPS、TCP、UDP、gRPC
    // 路由匹配    主机名、路径                        主机名、路径、请求头、查询参数、HTTP方法
    // 扩展能力    依赖控制器特定的annotations         提供标准化的filters和policies
    // 流量拆分    没有标准化机制                      原生支持按权重分配后端流量
    // Aspire API  AddIngress()                        AddGateway()

    // 使用AddIngress()，Aspire会生成一个networking.k8s.io/v1 Ingress资源，其中包含：
    // 1.路由规则
    // 2.TLS配置
    // 3.控制器所需的annotations

    // 使用AddGateway()，Aspire会生成
    // 1.gateway.networking.k8s.io/v1 Gateway资源，其中包含监听器，如果配置了TLS则会包含HTTPS443端口监听器，HTTP监听器使用80端口
    // 2.一个或多个绑定到Gateway的HTTPRoute资源，并按主机名进行分组

    var k8s = builder.AddKubernetesEnvironment("k8s");
    var ingress = k8s.AddIngress("public")
        .WithIngressClass("nginx")
        // 为后续未显式指定主机名的路径或路由设置默认主机名
        // 如果多次指定，则每条没有显式指定主机名的路径或路由都会应用到所有已配置的主机名
        .WithHostname("app.example.com")
        // Aspire负责完成TLS的初始引导流程：
        // 1.首次部署：Aspire生成一个自签名的临时TLS证书，并创建Kubernetes Secret，Ingress或Gateway可以立即成为有效资源，负载均衡器能够开始路由流量
        // 2.替换证书：配置证书管理方案，例如cert-manager，将自签名证书替换为由可信CA签发的正式证书，例如Let's Encrypt或ZeroSSL
        // 3.后续部署：已存在的Secret（其中包含正式证书）会被保留，初始引导步骤只会在Secret尚不存在时创建它
        // 自签名引导证书仅用于占位，在生产环境中，应配置cert-manager或提供正式证书
        // 不调用WithTls()则在不启用TLS的情况下部署，Ingress或Gateway只会通过HTTP提供服务
        .WithTls();

    var api = builder.AddDotnetProject("api", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj");
    var web = builder.AddDotnetProject("web", @"..\AspNetAspire.Api\AspNetAspire.Api.csproj");

    // Ingress的WithPath()，或者Gateway的WithRoute()，可以将特定URL路径的流量转发到Aspire服务
    // 每次调用都会添加一条规则
    // 默认情况下，WithPath()使用Prefix匹配模式，可以通过参数IngressPathType变更
    ingress.WithPath("/api", api.GetEndpoint("http"));
    ingress.WithPath("/", web.GetEndpoint("http"));
    // Ingress还提供了指定主机名的重载方法，让同一个Ingress根据不同的主机名将请求路由到不同后端
    ingress.WithPath("api.example.com", "/", api.GetEndpoint("http"));
    // 如果需要将所有未匹配的流量转发给同一个服务，可以使用WithDefaultBackend(endpoint)，它不会继承主机名
    // Gateway API的HTTPRoute最多支持16个主机名
    // 如果配置了TLS，Aspire 还会为每个尚无对应路由规则的TLS主机名添加一条转发到默认后端的规则，因为某些Ingress Controller要求每个TLS主机名都必须有匹配的路由规则
}

// Kubernetes - Gateway API on AKS
{
    // 未用到，暂不研究
}

// Kubernetes - Ingress on AKS
{
    // 未用到，暂不研究
}

builder.Build().Run();

/// <summary>
/// 自定义Annotation
/// Annotation本身不执行Metrics，只是负责保存这些数据，供其他组件使用
/// </summary>
public sealed class ServiceMetricsAnnotation
    : IResourceAnnotation
{
    public string MetricsPath { get; set; } = "/metrics";

    public int Port { get; set; } = 9090;

    public bool Enabled { get; set; } = true;

    public string[] AdditionalLabels { get; set; } = [];
}
/// <summary>
/// 资源添加Annotation的扩展方法
/// 规则约定：
/// 增加方法使用With命名
/// 提供合理的默认值
/// 返回Builder供后续链式调用
/// 提供完整的xml文档
/// </summary>
public static class ServiceMetricsExtensions
{
    public static IResourceBuilder<T> WithMetrics<T>(
        this IResourceBuilder<T> builder,
        string path = "/metrics",
        int port = 9090,
        params string[] labels)
        where T : class, IResource
    {
        var annotation = new ServiceMetricsAnnotation
        {
            MetricsPath = path,
            Port = port,
            Enabled = true,
            AdditionalLabels = labels
        };

        return builder.WithAnnotation(annotation);
    }

    public static IResourceBuilder<T> WithoutMetrics<T>(
        this IResourceBuilder<T> builder)
        where T : class, IResource
    {
        return builder.WithAnnotation(
            new ServiceMetricsAnnotation
            {
                Enabled = false
            });
    }
}

/// <summary>
/// Eventing Subscriber
/// </summary>
internal sealed class LifecycleLoggerSubscriber(ILogger<LifecycleLoggerSubscriber> logger)
    : IDistributedApplicationEventingSubscriber
{
    public Task SubscribeAsync(
        IDistributedApplicationEventing eventing,
        DistributedApplicationExecutionContext executionContext,
        CancellationToken cancellationToken)
    {
        eventing.Subscribe<BeforeStartEvent>((@event, ct) =>
        {
            logger.LogInformation("1. BeforeStartEvent");
            return Task.CompletedTask;
        });

        eventing.Subscribe<ResourceEndpointsAllocatedEvent>((@event, ct) =>
        {
            logger.LogInformation("2. {Resource} ResourceEndpointsAllocatedEvent", @event.Resource.Name);
            return Task.CompletedTask;
        });

        eventing.Subscribe<AfterResourcesCreatedEvent>((@event, ct) =>
        {
            logger.LogInformation("3. AfterResourcesCreatedEvent");
            return Task.CompletedTask;
        });

        return Task.CompletedTask;
    }
}

/// <summary>
/// 自定义资源命令-给Redis添加一个Clear Cache命令，点击之后执行Redis的FLUSHALL，清空所有缓存
/// </summary>
internal static class RedisResourceBuilderExtensions
{
    public static IResourceBuilder<RedisResource> WithClearCommand(
        this IResourceBuilder<RedisResource> builder)
    {
        var commandOptions = new CommandOptions
        {
            UpdateState = OnUpdateResourceState,// 决定命令当前是否可用，会在资源状态发生变化时重新调用
            IconName = "AnimalRabbitOff",// 决定命令当前是否可用
            IconVariant = IconVariant.Filled,// 图标样式，Regular或Filled
            Description = "Clear the cache",// 命令的描述
            ConfirmationMessage = "Are you sure you want to clear the cache?",// 执行命令前弹出确认消息
            IsHighlighted = true// 是否高亮显示
        };

        builder.WithCommand(
            name: "clear-cache",// 命令的内部名称
            displayName: "Clear Cache",// Dashboard中显示的名称
            executeCommand: context => OnRunClearCacheCommandAsync(builder, context),// 用户执行命令时真正运行的逻辑
            commandOptions: commandOptions);

        return builder;
    }

    private static async Task<ExecuteCommandResult> OnRunClearCacheCommandAsync(
        IResourceBuilder<RedisResource> builder,
        ExecuteCommandContext context)
    {
        var connectionString = await builder.Resource.GetConnectionStringAsync() ??
            throw new InvalidOperationException(
                $"Unable to get the '{context.ResourceName}' connection string.");

        await using var connection = ConnectionMultiplexer.Connect(connectionString);
        var database = connection.GetDatabase();
        await database.ExecuteAsync("FLUSHALL");

        return CommandResults.Success();
    }

    private static ResourceCommandState OnUpdateResourceState(
        UpdateCommandStateContext context)
    {
        var logger = context.Services.GetRequiredService<ILogger<Program>>();
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Updating resource state: {ResourceSnapshot}",
                context.ResourceSnapshot);// ResourceSnapshot是资源当前状态的不可变快照
        }

        return context.ResourceSnapshot.HealthStatus is HealthStatus.Healthy
            ? ResourceCommandState.Enabled
            : ResourceCommandState.Disabled;
    }
}

public class AzureBicepResource : Resource
{
    public AzureBicepResource(string name) : base(name)
    {
        // 通过ManifestPublishingCallbackAnnotation注册WriteToManifest回调方法，当Aspire发布资源清单时被调用
        Annotations.Add(new ManifestPublishingCallbackAnnotation(WriteToManifest));
    }

    // 将资源的参数序列化为JSON对象
    public virtual void WriteToManifest(ManifestPublishingContext context)
    {
        // 1.写入资源类型，将资源类型写入清单，标识该资源属于Azure Bicep类型
        context.Writer.WriteString("type", "azure.bicep.v0");
        // 2.写入相对路径，使用GetManifestRelativePath()获取相对于资源清单的路径，并将其写入JSON
        context.Writer.WriteString("path", context.GetManifestRelativePath("[path]"));
        // 3.写入参数对象，开始写入名为params的JSON 对象，用于保存资源参数
        context.Writer.WriteStartObject("params");
        // 遍历Parameters集合
        var parameters = new Dictionary<string, IManifestExpressionProvider>();
        foreach (var kv in parameters)
        {
            context.Writer.WritePropertyName(kv.Key);
            // 判断参数值是否实现了IManifestExpressionProvider
            // 是则使用ValueExpression获取发布时的表达式
            // 否则调用ToString()将其转换为字符串
            var v = kv.Value is IManifestExpressionProvider p ? p.ValueExpression : kv.Value?.ToString();
            context.Writer.WriteString(kv.Key, v ?? "");
            // 4.记录依赖资源，尝试将参数值引用的依赖资源添加到清单发布上下文中
            context.TryAddDependentResources(kv.Value);
        }
        // 结束params JSON对象的写入
        context.Writer.WriteEndObject();
    }
}