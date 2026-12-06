using System.Threading.Channels;
using CommUnity.Api.Data;

namespace CommUnity.Api.Services;

public sealed class MessageNotificationQueue(
    IServiceScopeFactory scopeFactory,
    ILogger<MessageNotificationQueue> logger) : BackgroundService
{
    public sealed record PushJob(int RecipientUserId, string Title, string Body, Dictionary<string, string> Data);
    public sealed record EmailJob(int MessageId, string RecipientEmail, string Subject, string Body);

    private readonly Channel<PushJob> _pushJobs = Channel.CreateBounded<PushJob>(new BoundedChannelOptions(256)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true,
        SingleWriter = false
    });

    private readonly Channel<EmailJob> _emailJobs = Channel.CreateBounded<EmailJob>(new BoundedChannelOptions(256)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true,
        SingleWriter = false
    });

    public ValueTask EnqueuePushAsync(PushJob job) => _pushJobs.Writer.WriteAsync(job);
    public ValueTask EnqueueEmailAsync(EmailJob job) => _emailJobs.Writer.WriteAsync(job);

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _pushJobs.Writer.TryComplete();
        _emailJobs.Writer.TryComplete();
        if (ExecuteTask is not null)
        {
            try
            {
                await ExecuteTask.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Message notification queues could not finish before shutdown.");
            }
        }

        await base.StopAsync(cancellationToken);
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(DeliverPushesAsync(stoppingToken), DeliverEmailsAsync(stoppingToken));

    private async Task DeliverPushesAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in _pushJobs.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var pushService = scope.ServiceProvider.GetRequiredService<PushNotificationService>();
                    await pushService.SendPushOnlyAsync(job.RecipientUserId, job.Title, job.Body, job.Data);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to deliver queued push notification for user {UserId}.", job.RecipientUserId);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task DeliverEmailsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in _emailJobs.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var emailService = scope.ServiceProvider.GetRequiredService<EmailService>();
                    await emailService.SendEmailAsync(job.RecipientEmail, job.Subject, job.Body, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to deliver queued email for message {MessageId}.", job.MessageId);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
