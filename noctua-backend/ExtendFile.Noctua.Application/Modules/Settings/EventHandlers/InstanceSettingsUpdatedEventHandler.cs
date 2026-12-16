using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Settings.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Settings.EventHandlers;

/// <summary>Configurações gravadas: descarta a cópia em cache para a próxima leitura ver o novo valor.</summary>
public class InstanceSettingsUpdatedEventHandler : INotificationHandler<InstanceSettingsUpdated>
{
    private readonly IInstanceSettingsCache _cache;

    public InstanceSettingsUpdatedEventHandler(IInstanceSettingsCache cache)
    {
        _cache = cache;
    }

    public Task Handle(InstanceSettingsUpdated notification, CancellationToken cancellationToken)
    {
        _cache.Invalidate();
        return Task.CompletedTask;
    }
}
