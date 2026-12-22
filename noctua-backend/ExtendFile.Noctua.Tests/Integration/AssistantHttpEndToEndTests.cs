using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>O assistente criando e editando automações com etapas HTTP: a proposta passa pelo guarda e vira rascunho (RN-I08, RN-I10, RN-I13).</summary>
public class AssistantHttpEndToEndTests : IAsyncLifetime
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

    private static string Proposal(string name, string url, string token = "{segredos.API_TOKEN}", string? extraStep = null) => JsonSerializer.Serialize(new
    {
        formatVersion = 3,
        noctuaVersion = "1.0.0",
        automations = new[]
        {
            new
            {
                name,
                definition = new
                {
                    destination = new { kind = "Board", name = "Deploys" },
                    steps = new object[]
                    {
                        new
                        {
                            key = "deploy", name = "Disparar deploy", actionType = "Http", instruction = "",
                            http = new
                            {
                                method = "Post", url,
                                headers = new[] { new { name = "Authorization", value = "Bearer " + token } },
                                query = Array.Empty<object>(), body = new { kind = "Json", text = """{"ref":"main"}""" }, acceptedStatuses = new[] { 200, 201 }
                            },
                            returnFields = new[] { new { name = "id", type = "Text" } },
                            links = extraStep is null ? null : new[] { new { to = extraStep } }
                        }
                    },
                    triggers = new[] { new { schedule = new { type = "Manual" } } }
                },
                pendencies = Array.Empty<object>()
            }
        },
        boards = new[] { new { name = "Deploys", columns = new[] { "Para revisar" } } }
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

    private async Task SecretAsync(string name = "API_TOKEN")
        => (await Client.PostAsJsonAsync("/api/v1/secrets", new { name, value = "valor-que-o-assistente-nunca-ve" })).EnsureSuccessStatusCode();

    [Fact]
    public async Task A_proposal_with_an_http_step_and_a_registered_secret_becomes_a_draft_with_the_request()
    {
        await SecretAsync();

        var created = await ReadAsync(await SendProposalAsync(Proposal("Deploy", "https://api.exemplo.com/deploy")));

        Assert.Equal("Draft", created.GetProperty("status").GetString());
        var step = created.GetProperty("definition").GetProperty("steps")[0];
        Assert.Equal("Http", step.GetProperty("actionType").GetString());
        var http = step.GetProperty("http");
        Assert.Equal("Post", http.GetProperty("method").GetString());
        Assert.Equal("https://api.exemplo.com/deploy", http.GetProperty("url").GetString());
        Assert.Equal("Bearer {segredos.API_TOKEN}", http.GetProperty("headers")[0].GetProperty("value").GetString());
        Assert.Equal("id", step.GetProperty("returnFields")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_secret_that_is_not_in_the_vault_is_refused_naming_it_and_nothing_is_created()
    {
        var response = await SendProposalAsync(Proposal("Deploy", "https://api.exemplo.com/deploy", token: "{segredos.INVENTADO}"));

        await response.AssertProblemOrValidationAsync("INVENTADO", "menu Segredos");
        Assert.DoesNotContain(await ItemsAsync(Client, "/api/v1/automations"), a => a.GetProperty("name").GetString() == "Deploy");
    }

    [Fact]
    public async Task A_credential_written_in_the_header_is_refused()
    {
        await SecretAsync();

        var response = await SendProposalAsync(Proposal("Deploy", "https://api.exemplo.com/deploy", token: "ghp_abcdefghijklmnopqrstuvwxyz0123"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("segredo", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Editing_replaces_the_request_of_the_same_automation_and_leaves_it_as_a_draft()
    {
        await SecretAsync();
        var created = await ReadAsync(await SendProposalAsync(Proposal("Deploy", "https://api.exemplo.com/deploy")));
        var id = created.GetProperty("id").GetGuid();

        var edited = await ReadAsync(await SendProposalAsync(Proposal("Deploy", "https://api.exemplo.com/v2/deploy"), automationId: id));

        Assert.Equal(id, edited.GetProperty("id").GetGuid());
        Assert.Equal("Draft", edited.GetProperty("status").GetString());
        Assert.Equal("https://api.exemplo.com/v2/deploy",
            edited.GetProperty("definition").GetProperty("steps")[0].GetProperty("http").GetProperty("url").GetString());
    }
}
