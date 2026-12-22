using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Entities;

/// <summary>
/// Ligação entre duas etapas (RN-S05, RN-S07, RN-S08). As saídas de uma etapa são avaliadas na ordem
/// <see cref="Order"/> (RN-S15). Não tem identidade própria entre versões: é identificada pelo par de etapas.
/// </summary>
public class StepLink
{
    public Guid Id { get; private set; }
    public Guid FromStepId { get; private set; }
    public Guid ToStepId { get; private set; }
    public int Order { get; private set; }
    public Condition? Condition { get; private set; }
    public LinkTiming? Timing { get; private set; }
    public bool RequiresApproval { get; private set; }

    /// <summary>Ação ao expirar e prorrogações da aprovação (RN-S26, RN-S28). Só tem efeito com <see cref="RequiresApproval"/>.</summary>
    public ApprovalPolicy ApprovalPolicy { get; private set; } = ApprovalPolicy.Default;

    private StepLink() { }

    internal StepLink(Guid fromStepId, Guid toStepId, int order, Condition? condition, LinkTiming? timing, bool requiresApproval, ApprovalPolicy? approvalPolicy = null)
    {
        Id = Guid.NewGuid();
        FromStepId = fromStepId;
        ToStepId = toStepId;
        Order = order;
        Condition = condition;
        Timing = timing;
        RequiresApproval = requiresApproval;
        ApprovalPolicy = approvalPolicy ?? ApprovalPolicy.Default;
    }
}
