using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Board;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Email;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Instance;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.ModelProfile;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.AutomationAssistant;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Notification;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Organization;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Secret;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Settings;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Todo;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Workspace;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Interceptor;
using ExtendFile.Noctua.Infrastructure.Repositories.Automation;
using ExtendFile.Noctua.Infrastructure.Repositories.Board;
using ExtendFile.Noctua.Infrastructure.Repositories.Email;
using ExtendFile.Noctua.Infrastructure.Repositories.Execution;
using ExtendFile.Noctua.Infrastructure.Repositories.Instance;
using ExtendFile.Noctua.Infrastructure.Repositories.ModelProfile;
using ExtendFile.Noctua.Infrastructure.Repositories.AutomationAssistant;
using ExtendFile.Noctua.Infrastructure.Repositories.Notification;
using ExtendFile.Noctua.Infrastructure.Repositories.Organization;
using ExtendFile.Noctua.Infrastructure.Repositories.Secret;
using ExtendFile.Noctua.Infrastructure.Repositories.Settings;
using ExtendFile.Noctua.Infrastructure.Repositories.Todo;
using ExtendFile.Noctua.Infrastructure.Repositories.Workspace;
using ExtendFile.Noctua.Infrastructure.Services.Settings;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.UnitOfWork;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private readonly DomainEventsBuffer _domainEvents;
    private readonly IPublisher _publisher;
    private readonly InstanceSettingsCache _settingsCache;

    private InstanceSettingsRepository? _instanceSettingsRepository;
    private AccessTokenRepository? _accessTokenRepository;
    private WorkspaceRepository? _workspaceRepository;
    private SecretRepository? _secretRepository;
    private ModelProfileRepository? _modelProfileRepository;
    private BoardRepository? _boardRepository;
    private CardRepository? _cardRepository;
    private TodoListRepository? _todoListRepository;
    private TodoItemRepository? _todoItemRepository;
    private AutomationRepository? _automationRepository;
    private RunRepository? _runRepository;
    private RunTaskLinkRepository? _runTaskLinkRepository;
    private NotificationRepository? _notificationRepository;
    private AssistantConversationRepository? _assistantConversationRepository;
    private EmailAccountRepository? _emailAccountRepository;
    private EmailTemplateRepository? _emailTemplateRepository;
    private AutomationEmailRepository? _automationEmailRepository;
    private FolderRepository? _folderRepository;
    private TagRepository? _tagRepository;

    public UnitOfWork(
        AppDbContext context,
        DomainEventsBuffer domainEvents,
        IPublisher publisher,
        InstanceSettingsCache settingsCache)
    {
        _context = context;
        _domainEvents = domainEvents;
        _publisher = publisher;
        _settingsCache = settingsCache;
    }

    public IInstanceSettingsRepository InstanceSettingsRepository
        => _instanceSettingsRepository ??= new InstanceSettingsRepository(_context, _settingsCache);

    public IAccessTokenRepository AccessTokenRepository
        => _accessTokenRepository ??= new AccessTokenRepository(_context);

    public IWorkspaceRepository WorkspaceRepository
        => _workspaceRepository ??= new WorkspaceRepository(_context);

    public ISecretRepository SecretRepository
        => _secretRepository ??= new SecretRepository(_context);

    public IModelProfileRepository ModelProfileRepository
        => _modelProfileRepository ??= new ModelProfileRepository(_context);

    public IBoardRepository BoardRepository
        => _boardRepository ??= new BoardRepository(_context);

    public ICardRepository CardRepository
        => _cardRepository ??= new CardRepository(_context);

    public ITodoListRepository TodoListRepository
        => _todoListRepository ??= new TodoListRepository(_context);

    public ITodoItemRepository TodoItemRepository
        => _todoItemRepository ??= new TodoItemRepository(_context);

    public IAutomationRepository AutomationRepository
        => _automationRepository ??= new AutomationRepository(_context);

    public IRunRepository RunRepository
        => _runRepository ??= new RunRepository(_context);

    public IRunTaskLinkRepository RunTaskLinkRepository
        => _runTaskLinkRepository ??= new RunTaskLinkRepository(_context);

    public IAssistantConversationRepository AssistantConversationRepository
        => _assistantConversationRepository ??= new AssistantConversationRepository(_context);

    public INotificationRepository NotificationRepository
        => _notificationRepository ??= new NotificationRepository(_context);

    public IEmailAccountRepository EmailAccountRepository
        => _emailAccountRepository ??= new EmailAccountRepository(_context);

    public IEmailTemplateRepository EmailTemplateRepository
        => _emailTemplateRepository ??= new EmailTemplateRepository(_context);

    public IAutomationEmailRepository AutomationEmailRepository
        => _automationEmailRepository ??= new AutomationEmailRepository(_context);

    public IFolderRepository FolderRepository
        => _folderRepository ??= new FolderRepository(_context);

    public ITagRepository TagRepository
        => _tagRepository ??= new TagRepository(_context);

    public async Task<int> CommitAsync(CancellationToken cancellationToken = default)
    {
        int affected;
        try
        {
            affected = await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            var entities = string.Join(", ", ex.Entries.Select(entry => $"{entry.Metadata.ClrType.Name}:{entry.State}"));
            // Descarta o estado obsoleto para que a nova tentativa recarregue do banco.
            _context.ChangeTracker.Clear();
            throw new ConcurrencyConflictException($"O registro foi alterado por outra operação concorrente. Entidades: {entities}", ex);
        }

        foreach (var domainEvent in _domainEvents.Drain())
            await _publisher.Publish(domainEvent, cancellationToken);

        return affected;
    }
}
