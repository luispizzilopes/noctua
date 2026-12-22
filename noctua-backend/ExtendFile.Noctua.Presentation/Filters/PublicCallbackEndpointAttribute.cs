namespace ExtendFile.Noctua.Presentation.Filters;

/// <summary>
/// Marca a rota pública do callback (RN-H36), a única fora do token Bearer além da configuração inicial e da sessão. Quem decide
/// o que ela libera lê esta marca nos metadados do endpoint: o <c>HostGuardMiddleware</c> aceita o <c>Host</c> da URL pública só
/// aqui, e o teste de arquitetura lista as rotas anônimas. Sem a marca, a rota não é de callback, qualquer que seja o caminho.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class PublicCallbackEndpointAttribute : Attribute;
