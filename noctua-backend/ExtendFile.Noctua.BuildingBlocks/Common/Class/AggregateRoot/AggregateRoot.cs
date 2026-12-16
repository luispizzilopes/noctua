using ExtendFile.Noctua.BuildingBlocks.Common.Class.Base;

namespace ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;

public abstract class AggregateRoot<TId> : Entity<TId> where TId : notnull
{
    /// <summary>
    /// Versão para concorrência otimista. Incrementada pela infraestrutura a cada gravação;
    /// o domínio nunca altera este valor.
    /// </summary>
    public long Version { get; private set; }

    protected AggregateRoot(TId id) : base(id) { }
    protected AggregateRoot() { }
}
