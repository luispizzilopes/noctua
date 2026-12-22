using System.Text;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

namespace ExtendFile.Noctua.Tests.Application.AutomationAssistant;

/// <summary>O assistente cria e edita etapas de HTTP com polling; a proposta é conferida antes de ir ao usuário (RN-H16 a RN-H19, RN-I13).</summary>
public class AssistantPollingTests
{
    private static readonly AssistantEmailCatalog Catalog = new([], [], ["API_TOKEN"], []);

    private static byte[] File(string step)
        => Encoding.UTF8.GetBytes($$"""{ "automations": [ { "name": "Deploy", "definition": { "steps": [ {{step}} ] } } ] }""");

    private static IReadOnlyList<string> Check(string polling, string actionType = "HttpPolling", string extra = "")
        => ProposalGuard.Check(
            File($$"""{ "key": "espera", "name": "Espera", "actionType": "{{actionType}}", "instruction": "" {{extra}} {{(polling.Length > 0 ? ", \"polling\": " + polling : "")}} }"""),
            false, [], Catalog);

    private const string Valid = """
        { "initial": { "method": "Post", "url": "https://api.exemplo.com/jobs",
            "headers": [ { "name": "Authorization", "value": "Bearer {segredos.API_TOKEN}" } ], "query": [] },
          "poll": { "method": "Get", "url": "https://api.exemplo.com/jobs/{requisicao.corpo.id}",
            "headers": [ { "name": "Authorization", "value": "Bearer {segredos.API_TOKEN}" } ], "query": [] },
          "success": [ { "kind": "Field", "field": "corpo.estado", "operator": "Equals", "value": "concluido" } ],
          "failure": [ { "kind": "Field", "field": "corpo.estado", "operator": "Equals", "value": "falhou" } ],
          "intervalSeconds": 30, "deadlineMinutes": 60 }
        """;

    [Fact]
    public void A_complete_polling_step_using_registered_secrets_passes()
        => Assert.Empty(Check(Valid));

    [Fact]
    public void A_polling_step_without_initial_request_and_without_failure_conditions_passes()
        => Assert.Empty(Check("""
            { "poll": { "method": "Get", "url": "https://api.exemplo.com/status", "headers": [], "query": [] },
              "success": [ { "kind": "Field", "field": "status", "operator": "Equals", "value": "200" } ] }
            """));

    [Fact]
    public void A_missing_polling_object_is_refused()
        => Assert.Contains(Check(string.Empty), p => p.Contains("precisa do objeto \"polling\""));

    [Fact]
    public void A_stray_polling_object_on_another_type_is_refused()
        => Assert.Contains(Check(Valid, actionType: "Http"), p => p.Contains("não é do tipo HttpPolling"));

    [Fact]
    public void A_polling_step_using_the_http_object_is_refused()
        => Assert.Contains(
            Check(Valid, extra: """, "http": { "method": "Get", "url": "https://x.com" }"""),
            p => p.Contains("dentro de \"polling\""));

    [Fact]
    public void A_missing_poll_request_or_url_is_refused()
    {
        Assert.Contains(Check("""{ "success": [ { "kind": "Field", "field": "status", "operator": "Equals", "value": "200" } ] }"""),
            p => p.Contains("polling.poll"));
        Assert.Contains(Check("""{ "poll": { "method": "Get" }, "success": [ { "kind": "Field", "field": "status", "operator": "Equals", "value": "200" } ] }"""),
            p => p.Contains("sem URL"));
    }

    [Fact]
    public void Without_a_success_condition_the_step_is_refused()
    {
        var withoutSuccess = Valid.Replace("""[ { "kind": "Field", "field": "corpo.estado", "operator": "Equals", "value": "concluido" } ]""", "[]");

        Assert.Contains(Check(withoutSuccess), p => p.Contains("condição de sucesso"));
    }

    [Fact]
    public void A_natural_language_condition_is_refused()
    {
        var problems = Check(Valid.Replace("""{ "kind": "Field", "field": "corpo.estado", "operator": "Equals", "value": "falhou" }""",
            """{ "kind": "NaturalLanguage", "question": "deu erro?" }"""));

        Assert.Contains(problems, p => p.Contains("polling.failure") && p.Contains("Field"));
    }

    [Fact]
    public void The_request_marker_needs_an_initial_request_and_is_refused_in_it()
    {
        var withoutInitial = """
            { "poll": { "method": "Get", "url": "https://api.exemplo.com/jobs/{requisicao.corpo.id}", "headers": [], "query": [] },
              "success": [ { "kind": "Field", "field": "status", "operator": "Equals", "value": "200" } ] }
            """;
        var markerInInitial = Valid.Replace("https://api.exemplo.com/jobs\"", "https://api.exemplo.com/jobs/{requisicao.corpo.id}\"");

        Assert.Contains(Check(withoutInitial), p => p.Contains("não tem requisição inicial"));
        Assert.Contains(Check(markerInInitial), p => p.Contains("só vale na consulta"));
    }

    [Fact]
    public void Secrets_and_credentials_are_checked_in_both_requests()
    {
        var unknown = Check(Valid.Replace("API_TOKEN", "INVENTADO"));
        var literal = Check(Valid.Replace("Bearer {segredos.API_TOKEN}", "Bearer abc"));

        Assert.Contains(unknown, p => p.Contains("requisição inicial") && p.Contains("\"INVENTADO\""));
        Assert.Contains(unknown, p => p.Contains("consulta da etapa") && p.Contains("\"INVENTADO\""));
        Assert.Contains(literal, p => p.Contains("credencial escrita") && p.Contains("consulta da etapa"));
    }

    [Fact]
    public void A_condition_path_outside_the_declared_return_fields_is_refused()
    {
        var problems = Check(Valid, extra: """, "returnFields": [ { "name": "url", "type": "Text" } ]""");

        Assert.Contains(problems, p => p.Contains("corpo.estado") && p.Contains("returnFields"));
        Assert.Empty(Check(Valid, extra: """, "returnFields": [ { "name": "estado", "type": "Text" } ]"""));
    }

    [Fact]
    public void The_prompt_teaches_the_polling_step_in_creation_and_in_editing()
    {
        foreach (var prompt in new[] { AssistantPrompt.Build(), AssistantPrompt.Build(editing: true) })
        {
            Assert.Contains("\"actionType\": \"HttpPolling\"", prompt);
            Assert.Contains("{requisicao.corpo.campo}", prompt);
            Assert.Contains("\"success\" é OBRIGATÓRIO", prompt);
            Assert.Contains("\"onExpire\"", prompt);
            Assert.Contains("preserve o bloco \"polling\"", prompt);
        }
    }
}
