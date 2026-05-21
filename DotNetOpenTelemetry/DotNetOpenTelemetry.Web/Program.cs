using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Collections;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.RegularExpressions;

namespace DotNetOpenTelemetry.Web;

/// <summary>
/// Opentelemetry demo on github
/// ASP.NET Core part
/// </summary>
class Program
{
    static async Task Main(string[] args)
    {
        // Custom metrics
        var customMeter = new Meter("Custom.Example", "1.0.0");
        var counter = customMeter.CreateCounter<int>("custom.count");

        // Custom ActivitySource
        var customActivitySource = new ActivitySource("Custom.Example");

        var builder = WebApplication.CreateBuilder(args);

        var tracingOtlpEndpoint = builder.Configuration["OTLP_ENDPOINT_URL"];
        var otel = builder.Services.AddOpenTelemetry();

        // Configure OpenTelemetry Resources with the application name
        otel.ConfigureResource(resource => resource.AddService(builder.Environment.ApplicationName));

        // Add metrics for ASP.NET Core and custom metrics and export to console
        otel.WithMetrics(metrics => metrics
            // Metrics provider from OpenTelemetry
            .AddAspNetCoreInstrumentation()
            // Metrics provides by ASP.NET Core in .NET 10
            .AddMeter("Microsoft.AspNetCore.Hosting")
            .AddMeter("Microsoft.AspNetCore.Server.Kestrel")
            .AddMeter(customMeter.Name)
            .AddMeter(nameof(OrderService))
            .AddConsoleExporter((exporterOptions, metricReaderOptions) =>
            {
                metricReaderOptions.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = 1000;
            })
        /* Add custom exporter
        .AddReader(new PeriodicExportingMetricReader(new CustomMetricExporter(), 3000)
        {
            TemporalityPreference = MetricReaderTemporalityPreference.Delta
        })
        */
        );

        // Add Tracing for ASP.NET Core and custom ActivitySource and export to console
        otel.WithTracing(tracing =>
        {
            tracing.AddAspNetCoreInstrumentation();
            tracing.AddHttpClientInstrumentation();
            tracing.AddSource(customActivitySource.Name);
            tracing.AddSource(nameof(OrderService));
            tracing.SetSampler(new ParentBasedSampler(new AlwaysOnSampler()));
            if (tracingOtlpEndpoint != null)
            {
                tracing.AddOtlpExporter(otlpOptions =>
                {
                    otlpOptions.Endpoint = new Uri(tracingOtlpEndpoint);
                });
            }
            else tracing.AddConsoleExporter();
        });

        // Configure OpenTelemetry Logging
        builder.Logging.ClearProviders();
        otel.WithLogging(logging =>
        {
            // Use the custom redaction processor
            logging.AddProcessor<CustomRedactionProcessor>();
            logging.AddConsoleExporter();
        });

        // Services or Modules use OpenTelemetry
        builder.Services.AddSingleton<OrderTelemetry>();
        builder.Services.AddSingleton<OrderService>();

        var app = builder.Build();

        app.MapGet("/", (ILogger<Program> logger) =>
        {
            counter.Add(1);

            using var activity = customActivitySource.StartActivity("CustomActivity");
            activity?.SetTag("greeting", "Hello World!");

            var user = new User("User123", 99.999m, "Pwd123", "4147421774406742", "123456@qq.com");
            logger.StaticLog(user.UserId, user.Scores);
            logger.DynamicLevelLog(LogLevel.Information, user.UserId, user.Scores);
            logger.ExceptionLog(new Exception("Mock exception for user operation"), user.UserId, user.Scores);
            logger.ComplexOjbectLog(user);
            logger.RedactionLog(user with { UserId = $"{user.UserId}<secret>" });

            // 日志级别判定，一般记录日志时无需使用这个判断，当涉及成本比较大的操作时可以使用
            if (logger.IsEnabled(LogLevel.Information))
            {
                // Database operation...
            }

            return "Ok";
        });

        app.MapGet("/order", (OrderService orderService) => orderService.CreateOrderAsync("user123", 99.99m));

        app.Run();
    }
}

/// <summary>
/// Custom meteric exporter
/// </summary>
public class CustomMetricExporter : BaseExporter<Metric>
{
    public override ExportResult Export(in Batch<Metric> batch)
    {
        Console.WriteLine($"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} Custom metric exporter");

        try
        {
            foreach (var metric in batch)
            {
                Console.WriteLine($"Metric: {metric.Name}, Type: {metric.MetricType}, Description: {metric.Description}");

                foreach (ref readonly var metricPoint in metric.GetMetricPoints())
                {
                    var msg = metric.MetricType switch
                    {
                        MetricType.LongSum => $"Value: {metricPoint.GetSumLong()}",
                        MetricType.LongGauge => $"Value: {metricPoint.GetGaugeLastValueLong()}",
                        MetricType.DoubleSum => $"Value: {metricPoint.GetSumDouble()}",
                        MetricType.DoubleGauge => $"Value: {metricPoint.GetGaugeLastValueDouble()}",
                        MetricType.Histogram => $"Count: {metricPoint.GetHistogramCount()}, Sum: {metricPoint.GetHistogramSum()}",
                        _ => "None"
                    };
                    Console.WriteLine(msg);

                    if (metricPoint.Tags.Count > 0)
                    {
                        Console.WriteLine("Tags: ");
                        foreach (var tag in metricPoint.Tags)
                        {
                            Console.WriteLine($"{tag.Key} = {tag.Value}");
                        }
                    }
                }
            }

            return ExportResult.Success;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.ToString());
            return ExportResult.Failure;
        }
    }
}

public record User(string UserId, decimal Scores, string Password, string CreditCard, string Email);

/// <summary>
/// 编译时日志记录源生成（https://learn.microsoft.com/zh-cn/dotnet/core/extensions/logging/source-generation）
/// 当使用LoggerMessageAttribute时，使用的类和方法必须为partial，且方法必须返回void，代码生成器在编译时触发，并生成partial方法的实现
/// 类和方法可以是静态也可以是实例
/// 静态使用（如下Log类）：ILogger的扩展方法
/// 实例使用（如OrderTelemetry类LogOrderCreated方法）：获取类中的一个ILogger或主构建函数ILogger参数作为日志记录器
/// EventId属性：日志事件的唯一标识符，通常用于日志过滤和分析，OpenTeletmetry会自动根据记录日志方法hash值生成EventId，无需手动指定（当需要统一事件编号时仍可手动指定，如10001-19999->用户系统，20001-29999->订单系统）
/// Level属性（如下DynamicLevelLog方法）：日志级别，若使用动态日志级别，则省略指定该属性，改为日志记录方法中传递LogLevel参数
/// Message属性：日志消息模板，支持格式说明符，如{Scores:E}表示以科学计数法格式化金额
/// 在源生成器的日志方法签名中，第一个ILogger、LogLevel和Exception参数会被源生成器识别并处理，后续参数则作为日志模板参数处理（如下ExceptionLog方法）
/// 日志方法参数的顺序没有约束，参数名称必须与日志消息模板中的占位符名称一致（不区分大小写）
/// 日志记录对象：安装依赖包Microsoft.Extensions.Telemetry.Abstractions，日志方法参数中使用[LogProperties]标记复杂对象参数，OmitReferenceName=true：日志属性省略属性名，如user.UserId=>UserId；IncludeProperties：指定记录对象的属性；ExcludeProperties：指定不记录对象的属性；IncludeSensitive（默认false）：记录包含[Sensitive]特性的属性
/// </summary>
public static partial class Log
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Static log by user {UserId} with scores {Scores:E}")]
    public static partial void StaticLog(this ILogger logger, string userId, decimal scores);

    [LoggerMessage(Message = "Dynamic level log by user {UserId} with scores {Scores}")]
    public static partial void DynamicLevelLog(this ILogger logger, LogLevel level, string userId, decimal scores);

    [LoggerMessage(Level = LogLevel.Error, Message = "Exception log by user {UserId} with scores {Scores}")]
    public static partial void ExceptionLog(this ILogger logger, Exception exception, string userId, decimal scores);

    [LoggerMessage(Level = LogLevel.Information, Message = "ComplexObject log")]
    public static partial void ComplexOjbectLog(this ILogger logger, [LogProperties(OmitReferenceName = true)] in User user);

    [LoggerMessage(Level = LogLevel.Information, Message = "Redaction log")]
    public static partial void RedactionLog(this ILogger logger, [LogProperties(OmitReferenceName = true)] in User user);
}

/// <summary>
/// 日志修订
/// 主要用于使用OpenTelemetry记录日志时，处理敏感信息（若需了解.net框架在日志中修订敏感信息，请参阅：https://learn.microsoft.com/zh-cn/dotnet/core/extensions/data-redaction?tabs=dotnet-cli、https://learn.microsoft.com/zh-cn/dotnet/core/extensions/data-classification?tabs=dotnet-cli）
/// 继承抽象类BaseProcessor，在日志记录前进行修订
/// </summary>
public sealed class CustomRedactionProcessor : BaseProcessor<LogRecord>
{
    public override void OnEnd(LogRecord data)
    {
        data.Attributes = data.Attributes is null ? null : new CustomClassWithRedactionEnumerator(data.Attributes);
    }
}

file sealed class CustomClassWithRedactionEnumerator : IReadOnlyList<KeyValuePair<string, object?>>
{
    private readonly IReadOnlyList<KeyValuePair<string, object?>> _state;

    public CustomClassWithRedactionEnumerator(IReadOnlyList<KeyValuePair<string, object?>> state)
    {
        _state = state;
    }

    public int Count => _state.Count;

    /// <summary>
    /// 包含"<secret>"的字符串将被替换为"***REDACTED***"
    /// </summary>
    public KeyValuePair<string, object?> this[int index]
    {
        get
        {
            // 基础示例
            {
                var item = _state[index];
                var entryVal = item.Value?.ToString();
                if (entryVal != null && entryVal.Contains("<secret>"))
                {
                    return new KeyValuePair<string, object?>(item.Key, "***REDACTED***");
                }

                return item;
            }

            // 常用的日志修订策略
            // 1.正则表达式匹配
            {
                var item = _state[index];
                var entryVal = item.Value?.ToString();
                if (entryVal != null)
                {
                    // Redact credit card numbers
                    var redactedValue = Regex.Replace(
                        entryVal,
                        @"\b(?:\d{4}[-\s]?){3}\d{4}\b",
                        "***CARD-REDACTED***");

                    // Redact email addresses
                    redactedValue = Regex.Replace(
                        redactedValue,
                        @"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,}\b",
                        "***EMAIL-REDACTED***");

                    if (redactedValue != entryVal)
                    {
                        return new KeyValuePair<string, object?>(item.Key, redactedValue);
                    }
                }

                return item;
            }
            // 2.指定修订的属性名
            {
                var item = _state[index];

                // Redact sensitive fields by name
                var sensitiveFields = new[] { "password", "ssn", "creditcard", "api_key" };
                if (sensitiveFields.Any(field => item.Key.Contains(field, StringComparison.OrdinalIgnoreCase)))
                {
                    return new KeyValuePair<string, object?>(item.Key, "***REDACTED***");
                }

                return item;
            }
            // 3.部分修订
            {
                var item = _state[index];
                var entryVal = item.Value?.ToString();

                if (item.Key.Equals("email", StringComparison.OrdinalIgnoreCase) && entryVal != null)
                {
                    var parts = entryVal.Split('@');
                    if (parts.Length == 2)
                    {
                        // Show first character of the username and the domain
                        var redactedEmail = $"{parts[0][0]}***@{parts[1]}";
                        return new KeyValuePair<string, object?>(item.Key, redactedEmail);
                    }
                }

                return item;
            }
        }
    }

    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        for (var i = 0; i < Count; i++)
        {
            yield return this[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}