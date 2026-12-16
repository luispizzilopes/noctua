namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>
/// Fonte única de tempo do Noctua. Sempre em UTC; a conversão para o fuso da
/// instância ou da automação acontece só na borda.
/// </summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
