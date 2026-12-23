namespace Dif.Common.Emailing.Infrastructure.Dispatch;

using System.Threading.Channels;
using Dif.Common.Emailing.Application.Messaging;
using Microsoft.Extensions.Logging;

/// <summary>
/// In-process, bounded and not persistent hand-off for the mail a request must not wait for. A full queue drops the
/// oldest message with a warning, so a burst never blocks a request. Messages still queued at shutdown are lost by design.
/// </summary>
public sealed partial class EmailDispatchChannel(ILogger<EmailDispatchChannel> logger) : IEmailDispatcher
{
    public const int Capacity = 100;

    private readonly Channel<TemplatedEmail> _channel = Channel.CreateBounded<TemplatedEmail>(new BoundedChannelOptions(Capacity)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
    });

    public ChannelReader<TemplatedEmail> Reader => _channel.Reader;

    public bool TryEnqueue(TemplatedEmail message)
    {
        if (_channel.Reader.Count >= Capacity)
        {
            LogDropping(logger);
        }

        return _channel.Writer.TryWrite(message);
    }

    [LoggerMessage(EventId = 2431, Level = LogLevel.Warning, Message = "Email dispatch queue is full; the oldest queued message is dropped.")]
    private static partial void LogDropping(ILogger logger);
}
