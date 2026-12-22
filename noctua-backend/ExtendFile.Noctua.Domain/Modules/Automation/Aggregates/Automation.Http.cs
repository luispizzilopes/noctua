using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Aggregates;

public partial class Automation
{
    /// <summary>Só a etapa do tipo HTTP tem requisição (RN-H02); a requisição em si é conferida por <see cref="HttpStepRules"/>.</summary>
    private static StepHttp? ValidateStepHttp(StepDocument document, string path, List<Error> errors)
    {
        if (document.ActionType != ActionType.Http)
        {
            if (document.Http is not null)
                errors.Add(AutomationErrors.Invalid($"{path}.http", "Só etapas do tipo HTTP têm requisição."));
            return null;
        }

        return HttpStepRules.Validate(document.Http ?? new StepHttp(HttpVerb.Get, string.Empty, [], []), $"{path}.http", errors);
    }

    /// <summary>Só a etapa do tipo HTTP com polling tem a definição de polling (RN-H16); o resto é conferido por <see cref="StepPollingRules"/>.</summary>
    private static StepPolling? ValidateStepPolling(StepDocument document, string path, List<Error> errors)
    {
        if (document.ActionType != ActionType.HttpPolling)
        {
            if (document.Polling is not null)
                errors.Add(AutomationErrors.Invalid($"{path}.polling", "Só etapas do tipo HTTP com polling têm essa definição."));
            return null;
        }

        var source = document.Polling ?? new StepPolling(null, new StepHttp(HttpVerb.Get, string.Empty, [], []), [], []);
        return StepPollingRules.Validate(source, $"{path}.polling", errors, document.ReturnFields);
    }

    /// <summary>Só a etapa do tipo HTTP com callback tem a definição de callback (RN-H29); o resto é conferido por <see cref="StepCallbackRules"/>.</summary>
    private static StepCallback? ValidateStepCallback(StepDocument document, string path, List<Error> errors)
    {
        if (document.ActionType != ActionType.HttpCallback)
        {
            if (document.Callback is not null)
                errors.Add(AutomationErrors.Invalid($"{path}.callback", "Só etapas do tipo HTTP com callback têm essa definição."));
            return null;
        }

        var source = document.Callback ?? new StepCallback(new StepHttp(HttpVerb.Post, string.Empty, [], []));
        return StepCallbackRules.Validate(source, $"{path}.callback", errors, document.ReturnFields);
    }

    /// <summary>Nomes que o retorno da etapa HTTP já preenche: não podem ser campos declarados (RN-H08).</summary>
    private static void CheckHttpReturnFields(ActionType type, IEnumerable<ReturnField> fields, string path, List<Error> errors)
    {
        var reserved = type switch
        {
            ActionType.Http => StepHttp.OutputFields,
            ActionType.HttpPolling => StepPolling.OutputFields,
            ActionType.HttpCallback => StepCallback.OutputFields,
            _ => null
        };
        if (reserved is null)
            return;

        foreach (var (field, index) in fields.Select((f, i) => (f, i)).Where(x => reserved.Contains(x.f.Name)))
            errors.Add(AutomationErrors.Invalid($"{path}.returnFields[{index}].name", $"\"{field.Name}\" já faz parte do retorno da etapa HTTP."));
    }

    /// <summary>
    /// Ao salvar, a requisição não pode citar etapa que não existe, que não vem antes dela no fluxo ou campo que a etapa de origem
    /// não produz (RN-H03). Só confere o que a etapa HTTP escreve; as demais etapas seguem conferidas na ativação.
    /// </summary>
    private static void ValidateHttpReferences(List<(Guid Id, StepSpec Spec, IReadOnlyList<LinkDocument> Links)> steps, List<Error> errors)
    {
        ValidateInitialResponseReferences(steps, errors);

        ValidateCallbackMarkers(steps, errors);

        if (steps.All(s => s.Spec.Http is null && s.Spec.Polling is null && s.Spec.Callback is null))
            return;

        var specByKey = steps.GroupBy(s => s.Spec.Key).ToDictionary(g => g.Key, g => g.First().Spec);
        var parents = steps.ToDictionary(s => s.Spec.Key, _ => new List<string>());
        foreach (var (_, spec, links) in steps)
            foreach (var link in links.Where(l => parents.ContainsKey(l.To)))
                parents[link.To].Add(spec.Key);

        for (var i = 0; i < steps.Count; i++)
        {
            var spec = steps[i].Spec;
            var texts = spec.Http?.Texts() ?? spec.Polling?.Texts() ?? spec.Callback?.Texts();
            if (texts is null)
                continue;

            var ancestors = new HashSet<string>();
            var stack = new Stack<string>(parents[spec.Key]);
            while (stack.Count > 0)
            {
                var key = stack.Pop();
                if (!ancestors.Add(key))
                    continue;
                foreach (var parent in parents[key])
                    stack.Push(parent);
            }

            var path = $"steps[{i}].http";
            var label = $"A etapa \"{spec.Name}\"";
            foreach (var reference in new Instruction(string.Join('\n', texts)).StepReferences())
            {
                if (!specByKey.TryGetValue(reference.StepKey, out var source))
                    errors.Add(AutomationErrors.Invalid(path, $"{label} referencia a etapa \"{reference.StepKey}\", que não existe."));
                else if (!ancestors.Contains(reference.StepKey))
                    errors.Add(AutomationErrors.Invalid(path, $"{label} referencia o resultado de \"{source.Name}\", que não vem antes dela no fluxo."));
                else if (!ProducesField(source, reference.Field))
                    errors.Add(AutomationErrors.Invalid(path,
                        $"{label} referencia o campo \"{reference.Field}\" de \"{source.Name}\", que ela não produz. Campos disponíveis: {string.Join(", ", AvailableFields(source))}."));
            }
        }
    }

    /// <summary>
    /// A resposta da requisição inicial só serve à consulta da própria etapa: nenhuma etapa seguinte a lê (RN-H17). Vale para a
    /// instrução e para as requisições de qualquer etapa.
    /// </summary>
    private static void ValidateInitialResponseReferences(List<(Guid Id, StepSpec Spec, IReadOnlyList<LinkDocument> Links)> steps, List<Error> errors)
    {
        var pollingKeys = steps.Where(s => s.Spec.ActionType == ActionType.HttpPolling).Select(s => s.Spec.Key).ToHashSet();
        if (pollingKeys.Count == 0)
            return;

        for (var i = 0; i < steps.Count; i++)
        {
            var spec = steps[i].Spec;
            var text = string.Join('\n', new[] { spec.Instruction }.Concat(spec.Http?.Texts() ?? []).Concat(spec.Polling?.Texts() ?? []));
            foreach (var reference in new Instruction(text).StepReferences().Where(r => pollingKeys.Contains(r.StepKey) && r.Field == "requisicao"))
                errors.Add(AutomationErrors.Invalid($"steps[{i}]",
                    $"A etapa \"{spec.Name}\" lê a resposta da requisição inicial de \"{reference.StepKey}\", que não faz parte do retorno da etapa: use {{requisicao.…}} só na consulta dela."));
        }
    }

    /// <summary>Campo (primeiro nível de <c>{etapas.chave.campo}</c>) que a etapa produz: o retorno padrão, os do tipo e os declarados.</summary>
    internal static bool ProducesField(StepSpec source, string field)
        => field.Length == 0
           || Defaults.StandardReturnFields.Contains(field)
           || (field == "itens" && source.Repeat is not null)   // lista de resultados de um bloco de repetição (RN-S19)
           || (source.ActionType == ActionType.Http && StepHttp.OutputFields.Contains(field))
           || (source.ActionType == ActionType.HttpPolling && StepPolling.OutputFields.Contains(field))
           || (source.ActionType == ActionType.HttpCallback && StepCallback.OutputFields.Contains(field))
           || source.ReturnFields.Any(f => f.Name == field);

    private static IEnumerable<string> AvailableFields(StepSpec source)
        => Defaults.StandardReturnFields
            .Concat(source.ActionType == ActionType.Http ? StepHttp.OutputFields : source.ActionType == ActionType.HttpPolling ? StepPolling.OutputFields : source.ActionType == ActionType.HttpCallback ? StepCallback.OutputFields : [])
            .Concat(source.ReturnFields.Select(f => f.Name))
            .Distinct();

    /// <summary>
    /// <c>{callback.url}</c> e <c>{callback.token}</c> só existem na requisição da própria etapa de callback (RN-H30): em qualquer
    /// outra etapa, ou na instrução, salvar é recusado.
    /// </summary>
    private static void ValidateCallbackMarkers(List<(Guid Id, StepSpec Spec, IReadOnlyList<LinkDocument> Links)> steps, List<Error> errors)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var spec = steps[i].Spec;
            var texts = new List<string> { spec.Instruction };
            texts.AddRange(spec.Http?.Texts() ?? []);
            texts.AddRange(spec.Polling?.Texts() ?? []);

            if (spec.ActionType != ActionType.HttpCallback && texts.Any(t => t.Contains("{callback.", StringComparison.Ordinal)))
                errors.Add(AutomationErrors.Invalid($"steps[{i}]",
                    $"A etapa \"{spec.Name}\" usa {{callback.…}}, que só existe na requisição de uma etapa HTTP com callback."));
        }
    }

    private static void CheckCallback(Step step, string path, string label, ActivationContext context, List<Error> errors)
    {
        var callback = step.Callback;
        if (callback is null || string.IsNullOrWhiteSpace(callback.Request.Url))
        {
            errors.Add(AutomationErrors.ActivationProblem($"{path}.callback.request.url", $"{label} precisa da URL da requisição."));
            return;
        }

        foreach (var secret in callback.Texts().SelectMany(t => ExtendFile.Noctua.Domain.Modules.Secret.Services.SecretReferences.Extract(t))
                     .Distinct().Where(s => !context.SecretNames.Contains(s)))
            errors.Add(AutomationErrors.ActivationProblem($"{path}.callback", $"{label} usa o segredo {secret}, que não existe no cofre."));
    }

    private static void CheckPolling(Step step, string path, string label, ActivationContext context, List<Error> errors)
    {
        var polling = step.Polling;
        if (polling is null || string.IsNullOrWhiteSpace(polling.Poll.Url))
        {
            errors.Add(AutomationErrors.ActivationProblem($"{path}.polling.poll.url", $"{label} precisa da URL da consulta."));
            return;
        }

        if (polling.Initial is { } initial && string.IsNullOrWhiteSpace(initial.Url))
            errors.Add(AutomationErrors.ActivationProblem($"{path}.polling.initial.url", $"{label} tem requisição inicial sem URL."));

        if (polling.Success.Count == 0)
            errors.Add(AutomationErrors.ActivationProblem($"{path}.polling.success", $"{label} precisa de uma condição de sucesso."));

        foreach (var secret in polling.Texts().SelectMany(t => ExtendFile.Noctua.Domain.Modules.Secret.Services.SecretReferences.Extract(t))
                     .Distinct().Where(s => !context.SecretNames.Contains(s)))
            errors.Add(AutomationErrors.ActivationProblem($"{path}.polling", $"{label} usa o segredo {secret}, que não existe no cofre."));
    }

    private static void CheckHttp(Step step, string path, string label, ActivationContext context, List<Error> errors)
    {
        var http = step.Http;
        if (http is null || string.IsNullOrWhiteSpace(http.Url))
        {
            errors.Add(AutomationErrors.ActivationProblem($"{path}.http.url", $"{label} precisa de uma URL."));
            return;
        }

        foreach (var secret in http.Texts().SelectMany(t => ExtendFile.Noctua.Domain.Modules.Secret.Services.SecretReferences.Extract(t))
                     .Distinct().Where(s => !context.SecretNames.Contains(s)))
            errors.Add(AutomationErrors.ActivationProblem($"{path}.http", $"{label} usa o segredo {secret}, que não existe no cofre."));
    }
}
