using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Organization.Services;

/// <summary>
/// Liga nomes digitados às etiquetas cadastradas (RN-A19): grafia equivalente reaproveita a existente; o que não existe
/// vira etiqueta nova, só gravada junto com a automação que a usa. Dentro da operação, o mesmo nome dá a mesma etiqueta.
/// </summary>
public class TagResolver
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly Dictionary<string, Tag> _created = new();

    public TagResolver(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Pela chave normalizada. Nomes inválidos ficam de fora: quem valida a definição reclama deles.</summary>
    public async Task<IReadOnlyDictionary<string, Tag>> ResolveAsync(IEnumerable<string?>? names, CancellationToken cancellationToken = default)
    {
        var parsed = (names ?? [])
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => TagName.Create(n))
            .Where(n => !n.IsError)
            .Select(n => n.Value)
            .GroupBy(n => n.Normalized)
            .Select(g => g.First())
            .ToList();
        if (parsed.Count == 0)
            return new Dictionary<string, Tag>();

        var existing = (await _unitOfWork.TagRepository.GetByNormalizedNamesAsync(parsed.Select(n => n.Normalized).ToList(), cancellationToken))
            .ToDictionary(t => t.NormalizedName);

        var result = new Dictionary<string, Tag>();
        foreach (var name in parsed)
        {
            if (existing.TryGetValue(name.Normalized, out var tag))
                result[name.Normalized] = tag;
            else
            {
                if (!_created.TryGetValue(name.Normalized, out tag))
                    _created[name.Normalized] = tag = Tag.Create(name, _clock.UtcNow);
                result[name.Normalized] = tag;
            }
        }

        return result;
    }
}
