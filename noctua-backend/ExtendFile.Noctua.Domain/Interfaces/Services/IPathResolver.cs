namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <param name="FullPath">Caminho absoluto normalizado (sem "..", sem barra final), mas com os links como o usuário digitou.</param>
/// <param name="CanonicalPath">Caminho com todos os links simbólicos resolvidos, em qualquer componente.</param>
public record ResolvedPath(string FullPath, string CanonicalPath, bool Exists, bool IsDirectory);

/// <summary>Acesso ao sistema de arquivos para validar espaços de trabalho; mantém a política de pastas sensíveis pura.</summary>
public interface IPathResolver
{
    ResolvedPath Resolve(string path);

    /// <summary>A pasta existe e pode ser lida agora.</summary>
    bool IsAccessible(string path);
}
