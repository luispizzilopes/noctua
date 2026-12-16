using MediatR;

namespace ExtendFile.Noctua.Tests.Support;

public class RecordingPublisher : IPublisher
{
    private readonly Func<object, Task>? _onPublish;

    public List<object> Published { get; } = new();

    public RecordingPublisher(Func<object, Task>? onPublish = null)
    {
        _onPublish = onPublish;
    }

    public async Task Publish(object notification, CancellationToken cancellationToken = default)
    {
        Published.Add(notification);
        if (_onPublish is not null)
            await _onPublish(notification);
    }

    public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : INotification
        => Publish((object)notification, cancellationToken);
}
