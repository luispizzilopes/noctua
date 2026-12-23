using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.AutomationAssistant;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Board;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Email;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Instance;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.ModelProfile;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Notification;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Organization;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Secret;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Settings;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Todo;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Workspace;

namespace ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

public interface IUnitOfWork
{
    IInstanceSettingsRepository InstanceSettingsRepository { get; }
    IAccessTokenRepository AccessTokenRepository { get; }
    IWorkspaceRepository WorkspaceRepository { get; }
    ISecretRepository SecretRepository { get; }
    IModelProfileRepository ModelProfileRepository { get; }
    IBoardRepository BoardRepository { get; }
    ICardRepository CardRepository { get; }
    ITodoListRepository TodoListRepository { get; }
    ITodoItemRepository TodoItemRepository { get; }
    IAutomationRepository AutomationRepository { get; }
    IRunRepository RunRepository { get; }
    IRunTaskLinkRepository RunTaskLinkRepository { get; }
    INotificationRepository NotificationRepository { get; }
    IEmailAccountRepository EmailAccountRepository { get; }
    IEmailTemplateRepository EmailTemplateRepository { get; }
    IAutomationEmailRepository AutomationEmailRepository { get; }
    IFolderRepository FolderRepository { get; }
    ITagRepository TagRepository { get; }
    IAssistantConversationRepository AssistantConversationRepository { get; }

    /// <summary>
    /// Grava todas as alterações da operação de uma só vez e, depois do commit,
    /// publica os domain events dos agregados alterados.
    /// </summary>
    Task<int> CommitAsync(CancellationToken cancellationToken = default);
}
