using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Organization.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Aggregates;

/// <summary>
/// Organização por pasta e etiqueta (RN-A17 a RN-A22). Pasta não faz parte da definição, então mover não gera versão
/// (RN-A08); etiquetas fazem, e quem chama registra a versão como numa edição.
/// </summary>
public partial class Automation
{
    /// <summary>Move para a pasta (nulo = raiz). Não mexe em gatilhos, permissões nem execuções.</summary>
    public ErrorOr<Success> MoveToFolder(Guid? folderId, DateTime nowUtc)
    {
        if (IsDeleted)
            return AutomationErrors.NotFound;

        FolderId = folderId;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>Acrescenta a etiqueta; já tê-la não é erro (devolve falso quando nada mudou).</summary>
    public ErrorOr<bool> AddTag(Tag tag, DateTime nowUtc)
    {
        if (IsDeleted)
            return AutomationErrors.NotFound;
        if (Status == Enums.AutomationStatus.Archived)
            return AutomationErrors.Archived;
        if (_tags.Any(t => t.TagId == tag.Id))
            return false;
        if (_tags.Count >= Defaults.MaxTags)
            return OrganizationErrors.TagLimit;

        _tags.Add(new AutomationTag(tag));
        UpdatedAtUtc = nowUtc;
        return true;
    }

    /// <summary>Tira a etiqueta; não tê-la não é erro (devolve falso quando nada mudou).</summary>
    public ErrorOr<bool> RemoveTag(Guid tagId, DateTime nowUtc)
    {
        if (IsDeleted)
            return AutomationErrors.NotFound;
        if (Status == Enums.AutomationStatus.Archived)
            return AutomationErrors.Archived;
        if (_tags.RemoveAll(t => t.TagId == tagId) == 0)
            return false;

        UpdatedAtUtc = nowUtc;
        return true;
    }

    /// <summary>
    /// Troca <paramref name="from"/> por <paramref name="to"/> ao mesclar etiquetas (RN-A20): nunca duplica, mesmo que a
    /// automação já tenha a de destino. Funciona em qualquer estado, inclusive arquivada, para a origem poder sumir.
    /// </summary>
    public bool ReplaceTag(Guid from, Tag to, DateTime nowUtc)
    {
        if (_tags.RemoveAll(t => t.TagId == from) == 0)
            return false;
        if (_tags.All(t => t.TagId != to.Id))
            _tags.Add(new AutomationTag(to));

        UpdatedAtUtc = nowUtc;
        return true;
    }
}
