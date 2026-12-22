using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Constants;

/// <summary>Limites e padrões da definição de uma automação.</summary>
public static class Defaults
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 1000;
    public const int MaxSteps = 50;                 // limite por automação (design: documento inteiro)
    public const int MaxLinksPerStep = 20;
    public const int MaxTriggers = 20;
    public const int MaxTags = 20;
    public const int TagMaxLength = 30;
    public const int MaxVariables = 50;
    public const int VariableValueMaxLength = 2000;
    public const int VariableDescriptionMaxLength = 300;
    public const int StepNameMaxLength = 100;
    public const int StepKeyMaxLength = 40;
    public const int InstructionMaxLength = 50_000;
    public const int MaxReturnFields = 30;
    public const int MaxContextFiles = 20;
    public const int ContextFileMaxLength = 500;
    public const int MaxListEntries = 50;           // sites, comandos e integrações liberados
    public const int ListEntryMaxLength = 200;
    public const int ConditionValueMaxLength = 200;
    public const int QuestionMaxLength = 500;
    public const int MaxDelayMinutes = 60 * 24 * 30;
    public const int MaxStepDurationMinutes = 60 * 24;
    public const int DefaultStepDurationMinutes = 30;       // todos os tipos, exceto Código
    public const int DefaultCodeStepDurationMinutes = 90;
    public const int DefaultHttpStepDurationMinutes = 10;
    public const int MaxRetriesMin = 0;
    public const int MaxRetriesMax = 10;
    public const int MaxRunsLimit = 1_000_000;
    public const int MaxIntervalMinutes = 60 * 24 * 365;
    public const string CopySuffix = " (cópia)";

    public const TaskCreationMode DefaultTaskCreationMode = TaskCreationMode.PerRun;
    public const MissedRunPolicy DefaultMissedRunPolicy = MissedRunPolicy.RunOnce;
    public const OverlapPolicy DefaultOverlapPolicy = OverlapPolicy.Skip;
    public const AutomationPriority DefaultPriority = AutomationPriority.Normal;

    /// <summary>Marcadores com significado próprio nas instruções; não podem ser nomes de variáveis.</summary>
    public static readonly IReadOnlyList<string> ReservedPlaceholders = ["item", "data", "hora", "etapas", "segredos"];

    /// <summary>Nomes de campo de retorno que o próprio sistema já preenche (RN-S12).</summary>
    public static readonly IReadOnlyList<string> StandardReturnFields = ["status", "resumo", "conteudo", "artefatos"];

    public static class Templates
    {
        public const string DailyResearchKey = "pesquisa-diaria";
        public const string DailyResearchName = "Pesquisa diária";
        public const string ResearchPlanPrKey = "pesquisa-plano-pr";
        public const string ResearchPlanPrName = "Pesquisa → Plano → PR";
        public const string UpdateSheetKey = "atualizar-planilha";
        public const string UpdateSheetName = "Atualizar planilha";
    }
}
