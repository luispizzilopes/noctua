using ExtendFile.Noctua.BuildingBlocks.Common.Interfaces.Events;

namespace ExtendFile.Noctua.Domain.Modules.Instance.Events;

public record AccessTokenRevoked(Guid TokenId) : IDomainEvent;
