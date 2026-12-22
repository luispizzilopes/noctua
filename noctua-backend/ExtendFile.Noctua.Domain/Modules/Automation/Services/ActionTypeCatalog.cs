using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>Padrões de um tipo de ação (tabela "Tipos de ação"): o usuário pode personalizar tudo depois.</summary>
public sealed record ActionTypeProfile(
    ActionType Type,
    string DisplayName,
    PermissionSet Permissions,
    IReadOnlyList<ReturnField> ReturnFields,
    int MaxDurationMinutes,
    bool RequiresRepository);

/// <summary>Os tipos de ação com permissões, retorno e tempo máximo padrão. A Application só consulta.</summary>
public static class ActionTypeCatalog
{
    private static readonly IReadOnlyList<string> CodeCommands = ["git", "gh", "npm test", "dotnet test", "pytest"];

    private static readonly IReadOnlyDictionary<ActionType, ActionTypeProfile> Profiles = new[]
    {
        new ActionTypeProfile(ActionType.WebResearch, "Pesquisa na web",
            PermissionSet.Blocked with { WebAccess = true },
            [new("itens", ReturnFieldType.TextList), new("fontes", ReturnFieldType.TextList)],
            Defaults.DefaultStepDurationMinutes, false),

        new ActionTypeProfile(ActionType.DataCollection, "Coleta de dados",
            PermissionSet.Blocked with { WebAccess = true, WriteFiles = true },
            [new("dados", ReturnFieldType.ObjectList), new("fontes", ReturnFieldType.TextList)],
            Defaults.DefaultStepDurationMinutes, false),

        new ActionTypeProfile(ActionType.Files, "Arquivos",
            PermissionSet.Blocked with { WriteFiles = true },
            [new("arquivos", ReturnFieldType.TextList)],
            Defaults.DefaultStepDurationMinutes, false),

        new ActionTypeProfile(ActionType.Code, "Código em repositório",
            PermissionSet.Blocked with { WriteFiles = true, AllowedCommands = CodeCommands, PushCode = true },
            [new("branch", ReturnFieldType.Text), new("link_pr", ReturnFieldType.Text), new("status_testes", ReturnFieldType.Text)],
            Defaults.DefaultCodeStepDurationMinutes, true),

        new ActionTypeProfile(ActionType.Planning, "Planejamento",
            PermissionSet.Blocked with { WriteFiles = true },
            [new("plano", ReturnFieldType.Text)],
            Defaults.DefaultStepDurationMinutes, false),

        new ActionTypeProfile(ActionType.Script, "Script",
            PermissionSet.Blocked,
            [new("saida", ReturnFieldType.Text), new("interpretacao", ReturnFieldType.Text)],
            Defaults.DefaultStepDurationMinutes, false),

        new ActionTypeProfile(ActionType.Free, "Livre",
            PermissionSet.Blocked,
            [],
            Defaults.DefaultStepDurationMinutes, false),

        new ActionTypeProfile(ActionType.Email, "E-mail",
            PermissionSet.Blocked,
            [new("assunto", ReturnFieldType.Text), new("destinatarios", ReturnFieldType.TextList)],
            Defaults.DefaultStepDurationMinutes, false),

        // Sem permissões, modelo nem espaço; o retorno (status, cabecalhos, corpo, duracao_ms) é padrão, e os campos declarados são do usuário.
        new ActionTypeProfile(ActionType.Http, "HTTP",
            PermissionSet.Blocked,
            [],
            Defaults.DefaultHttpStepDurationMinutes, false),

        // Como o HTTP: sem permissões, modelo nem espaço. O tempo máximo vale por consulta; o prazo do polling vale para o conjunto (RN-H22).
        new ActionTypeProfile(ActionType.HttpPolling, "HTTP com polling",
            PermissionSet.Blocked,
            [],
            Defaults.DefaultHttpStepDurationMinutes, false),

        // Como o HTTP: sem permissões, modelo nem espaço. O tempo máximo vale só para a requisição inicial; a espera tem o prazo próprio (RN-H32).
        new ActionTypeProfile(ActionType.HttpCallback, "HTTP com callback",
            PermissionSet.Blocked,
            [],
            Defaults.DefaultHttpStepDurationMinutes, false)
    }.ToDictionary(p => p.Type);

    public static IReadOnlyCollection<ActionTypeProfile> All => Profiles.Values.ToList();

    public static ActionTypeProfile Get(ActionType type) => Profiles[type];
}
