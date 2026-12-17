using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetGitProfile;

/// <summary>O perfil de git da máquina (<c>user.name</c> e <c>user.email</c>), só para exibir; nada é gravado nem enviado.</summary>
public class GetGitProfileUseCase : IUseCase
{
    private readonly IGitService _git;

    public GetGitProfileUseCase(IGitService git)
    {
        _git = git;
    }

    public async Task<ErrorOr<GitProfileResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var profile = await _git.GetUserProfileAsync(cancellationToken);
        return new GitProfileResponse(profile?.Name, profile?.Email);
    }
}
