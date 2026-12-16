namespace ExtendFile.Noctua.Domain.Modules.Board.Aggregates;

/// <summary>Coluna de um quadro. Só existe dentro do <see cref="Board"/>, que garante nomes únicos e a ordem.</summary>
public class BoardColumn
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;

    /// <summary>Índice da coluna no quadro (0 = primeira); o quadro mantém a numeração contínua.</summary>
    public int Position { get; internal set; }

    private BoardColumn() { }

    internal BoardColumn(string name, int position)
    {
        Id = Guid.NewGuid();
        Name = name;
        Position = position;
    }

    internal void Rename(string name) => Name = name;
}
