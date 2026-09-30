using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Eventing;
using Aspire.Hosting.Lifecycle;
using Microsoft.Extensions.Logging;

namespace AspNetAspire.CustomResource;

// Eventing Subscriber
public sealed class CustomEventingSubscriber(ResourceNotificationService notification, ResourceLoggerService loggerService)
    : IDistributedApplicationEventingSubscriber
{
    public Task SubscribeAsync(IDistributedApplicationEventing eventing, DistributedApplicationExecutionContext executionContext, CancellationToken cancellationToken)
    {
        // 当AppHost中的Resource都创建完成后执行
        eventing.Subscribe<AfterResourcesCreatedEvent>(async (@event, ct) =>
        {
            // 找到所有CustomResource
            foreach (var resource in @event.Model.Resources.OfType<CustomResource>())
            {
                var logger = loggerService.GetLogger(resource);
                logger.LogInformation("MailDev server ready at {Name}", resource.Name);

                // 更新Dashboard状态
                await notification.PublishUpdateAsync(resource, s => s with
                {
                    //State = KnownResourceStates.Running,
                    State = new ResourceStateSnapshot("Indexing", KnownResourceStateStyles.Info), // 可以自定义状态
                    StartTimeStamp = DateTime.UtcNow
                });
            }
        });

        return Task.CompletedTask;
    }
}