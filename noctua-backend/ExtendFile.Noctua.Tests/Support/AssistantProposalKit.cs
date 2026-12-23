using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>
/// Aplica pela API uma proposta já pronta (sem chamar o Claude): grava numa conversa uma resposta de proposta com o arquivo dado e
/// confirma pelo endpoint de aplicação, como a tela faz (RN-I17). Serve aos testes que exercitam as regras da proposta, não a conversa.
/// </summary>
public static class AssistantProposalKit
{
    public const string ConversationsUrl = "/api/v1/assistant/conversations";

    public static async Task<(Guid ConversationId, Guid MessageId)> SeedAsync(
        NoctuaWebApplicationFactory factory, HttpClient client, string file, Guid? automationId = null)
    {
        var created = await client.PostAsJsonAsync(ConversationsUrl, new { automationId });
        created.EnsureSuccessStatusCode();
        using var json = await created.ReadJsonAsync();
        var conversationId = json.RootElement.GetProperty("id").GetGuid();

        var reply = JsonSerializer.Serialize(new
        {
            kind = "proposal",
            message = "Proposta pronta.",
            suggestions = Array.Empty<string>(),
            needs = Array.Empty<object>(),
            proposal = new
            {
                fileContent = file,
                analysis = new { analysisHash = HashOf(Encoding.UTF8.GetBytes(file)) },
                opensPullRequests = false
            }
        });

        using var scope = factory.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var conversation = (await unitOfWork.AssistantConversationRepository.GetByIdAsync(conversationId))!;
        var message = conversation.AddExchange("criar", "Proposta pronta.", reply, true, scope.ServiceProvider.GetRequiredService<IClock>().UtcNow).Value;
        await unitOfWork.CommitAsync();
        return (conversationId, message.Id);
    }

    public static async Task<HttpResponseMessage> ApplyAsync(
        NoctuaWebApplicationFactory factory, HttpClient client, string file, Guid? automationId = null, string? newName = null)
    {
        var (conversationId, messageId) = await SeedAsync(factory, client, file, automationId);
        return await client.PostAsJsonAsync($"{ConversationsUrl}/{conversationId}/messages/{messageId}/apply", new { newName });
    }
}
