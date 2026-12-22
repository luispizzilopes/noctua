using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>O assistente criando e editando automações com etapa de callback: a proposta passa pelo guarda e vira rascunho (RN-I08, RN-I10, RN-I13, RN-H29).</summary>
public class AssistantCallbackEndToEndTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;
    private HttpClient Client => _kit.Client;

    public async Task InitializeAsync()
    {
        _kit = await RunEngineKit.CreateAsync();
        await _kit.SetLimitsAsync();
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private static string Proposal(
        string name, string url = "https://api.exemplo.com/relatorios", string token = "{segredos.API_TOKEN}", string secretName = "ASSINATURA",
        int deadline = 120, string bodyText = """{"callback":"{callback.url}"}""") => JsonSerializer.Serialize(new
    {
        formatVersion = 5,
        noctuaVersion = "1.0.0",
        automations = new[]
        {
            new
            {
                name,
                definition = new
                {
                    destination = new { kind = "Board", name = "Relatórios" },
                    steps = new object[]
                    {
                        new
                        {
                            key = "relatorio", name = "Gerar relatório", actionType = "HttpCallback", instruction = "",
                            callback = new
                            {
                                request = new
                                {
                                    method = "Post", url, headers = new[] { new { name = "Authorization", value = "Bearer " + token } },
                                    query = Array.Empty<object>(), body = new { kind = "Json", text = bodyText }, acceptedStatuses = new[] { 202 }
                                },
                                deadlineMinutes = deadline, onExpire = "Expire", maxExtensions = 3,
                                failure = new[] { new { kind = "Field", field = "corpo.estado", @operator = "Equals", value = "failed" } },
                                sender = new { kind = "HmacSha256", header = "X-Signature", secretName },
                                storeBody = false
                            },
                            returnFields = new[] { new { name = "url", type = "Text" }, new { name = "estado", type = "Text" } }
                        }
                    },
                    triggers = new[] { new { schedule = new { type = "Manual" } } }
                },
                pendencies = Array.Empty<object>()
            }
        },
        boards = new[] { new { name = "Relatórios", columns = new[] { "Para revisar" } } }
    });

    private async Task<HttpResponseMessage> SendProposalAsync(string file, Guid? automationId = null)
        => await Client.PostAsJsonAsync("/api/v1/automation-assistant/create", new
        {
            fileContent = file,
            analysisHash = HashOf(Encoding.UTF8.GetBytes(file)),
            paths = Array.Empty<object>(),
            opensPullRequests = false,
            automationId
        });

    private async Task SecretsAsync(params string[] names)
    {
        foreach (var name in names)
            (await Client.PostAsJsonAsync("/api/v1/secrets", new { name, value = "valor-que-o-assistente-nunca-ve-" + name })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task A_proposal_with_a_callback_step_and_registered_secrets_becomes_a_draft_with_the_whole_definition()
    {
        await SecretsAsync("API_TOKEN", "ASSINATURA");

        var created = await ReadAsync(await SendProposalAsync(Proposal("Relatório")));

        Assert.Equal("Draft", created.GetProperty("status").GetString());
        var step = created.GetProperty("definition").GetProperty("steps")[0];
        Assert.Equal("HttpCallback", step.GetProperty("actionType").GetString());
        var callback = step.GetProperty("callback");
        Assert.Equal("https://api.exemplo.com/relatorios", callback.GetProperty("request").GetProperty("url").GetString());
        Assert.Contains("{callback.url}", callback.GetProperty("request").GetProperty("body").GetProperty("text").GetString());
        Assert.Equal(120, callback.GetProperty("deadlineMinutes").GetInt32());
        Assert.Equal("ASSINATURA", callback.GetProperty("sender").GetProperty("secretName").GetString());
        Assert.Equal("corpo.estado", callback.GetProperty("failure")[0].GetProperty("field").GetString());
        Assert.Equal("url", step.GetProperty("returnFields")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_sender_secret_that_is_not_in_the_vault_is_refused_naming_it_and_nothing_is_created()
    {
        await SecretsAsync("API_TOKEN");

        var response = await SendProposalAsync(Proposal("Relatório"));

        await response.AssertProblemOrValidationAsync("ASSINATURA", "API_TOKEN");
        Assert.DoesNotContain(await ItemsAsync(Client, "/api/v1/automations"), a => a.GetProperty("name").GetString() == "Relatório");
    }

    [Fact]
    public async Task A_credential_written_in_the_request_header_is_refused()
    {
        await SecretsAsync("API_TOKEN", "ASSINATURA");

        var response = await SendProposalAsync(Proposal("Relatório", token: "ghp_abcdefghijklmnopqrstuvwxyz0123"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("segredo", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_deadline_above_thirty_days_is_refused_before_anything_is_created()
    {
        await SecretsAsync("API_TOKEN", "ASSINATURA");

        var response = await SendProposalAsync(Proposal("Relatório", deadline: 45 * 24 * 60));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("30 dias", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Editing_changes_the_callback_of_the_same_automation_and_leaves_it_as_a_draft()
    {
        await SecretsAsync("API_TOKEN", "ASSINATURA");
        var created = await ReadAsync(await SendProposalAsync(Proposal("Relatório")));
        var id = created.GetProperty("id").GetGuid();

        var edited = await ReadAsync(await SendProposalAsync(Proposal("Relatório", url: "https://api.exemplo.com/v2/relatorios", deadline: 240), automationId: id));

        Assert.Equal(id, edited.GetProperty("id").GetGuid());
        Assert.Equal("Draft", edited.GetProperty("status").GetString());
        var callback = edited.GetProperty("definition").GetProperty("steps")[0].GetProperty("callback");
        Assert.Equal("https://api.exemplo.com/v2/relatorios", callback.GetProperty("request").GetProperty("url").GetString());
        Assert.Equal(240, callback.GetProperty("deadlineMinutes").GetInt32());
    }
}
