using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Infrastructure.Services.Git;
using ExtendFile.Noctua.Infrastructure.Services.Paths;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class WorkspaceApiTests : IDisposable
{
    private const string Url = "/api/v1/workspaces";

    private readonly TempDirectory _work = new();   // as pastas que viram espaços de trabalho
    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
        _work.Dispose();
    }

    private NoctuaWebApplicationFactory NewFactory(Action<IServiceCollection>? configure = null)
    {
        var factory = new NoctuaWebApplicationFactory { ConfigureServices = configure };
        _disposables.Add(factory);
        return factory;
    }

    private string Folder(string name)
    {
        var path = _work.Combine(name);
        Directory.CreateDirectory(path);
        return path;
    }

    private static object Body(
        string name, string path, string? description = null, string? baseBranch = null, string? localChangesPolicy = null)
        => new { name, path, description, baseBranch, localChangesPolicy };

    private static async Task<JsonDocument> CreateOkAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync(Url, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static async Task<IReadOnlyDictionary<string, string>> ValidationErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value[0].GetString()!);
    }

    private static string CanonicalOf(string path) => new PathResolver().Resolve(path).CanonicalPath;

    // ---------- escolher e conferir a pasta

    private sealed class FakeFolderPicker(string? path) : IFolderPicker
    {
        public Task<ErrorOr.ErrorOr<string?>> PickAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<ErrorOr.ErrorOr<string?>>(path);
    }

    [Fact]
    public async Task Pick_folder_returns_the_path_chosen_in_the_system_dialog()
    {
        var folder = Folder("planilhas");
        using var factory = NewFactory(services => services.AddSingleton<IFolderPicker>(new FakeFolderPicker(folder)));
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsync($"{Url}/pick-folder", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.Equal(folder, json.RootElement.GetProperty("path").GetString());
    }

    [Fact]
    public async Task Pick_folder_returns_a_null_path_when_the_dialog_is_cancelled()
    {
        using var factory = NewFactory(services => services.AddSingleton<IFolderPicker>(new FakeFolderPicker(null)));
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsync($"{Url}/pick-folder", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("path").ValueKind);
    }

    [Fact]
    public async Task Inspect_treats_a_folder_with_dot_git_as_a_repository_and_lists_branches()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var repo = GitTestHelper.InitRepository(_work.Combine("kerdos"));
        GitTestHelper.Run(repo, "branch", "develop");

        var response = await client.GetAsync($"{Url}/inspect?path={Uri.EscapeDataString(repo)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        var root = json.RootElement;
        Assert.Equal("Repository", root.GetProperty("kind").GetString());
        Assert.Equal("kerdos", root.GetProperty("suggestedName").GetString());
        Assert.Equal("main", root.GetProperty("defaultBranch").GetString());
        Assert.Contains(root.GetProperty("branches").EnumerateArray(), b => b.GetString() == "develop");
    }

    [Fact]
    public async Task Inspect_treats_a_folder_without_dot_git_as_a_plain_folder()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = Folder("planilhas");

        var response = await client.GetAsync($"{Url}/inspect?path={Uri.EscapeDataString(folder)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.Equal("Folder", json.RootElement.GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("defaultBranch").ValueKind);
    }

    [Fact]
    public async Task Inspect_refuses_a_sensitive_folder()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"{Url}/inspect?path={Uri.EscapeDataString("/etc")}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- cadastro

    [Fact]
    public async Task Plain_folder_is_registered_as_a_folder_with_its_canonical_path()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = Folder("planilhas");

        using var created = await CreateOkAsync(client, Body("Planilhas", folder, "Cotações"));

        var root = created.RootElement;
        Assert.NotEqual(Guid.Empty, root.GetProperty("id").GetGuid());
        Assert.Equal("Planilhas", root.GetProperty("name").GetString());
        Assert.Equal("Cotações", root.GetProperty("description").GetString());
        Assert.Equal(CanonicalOf(folder), root.GetProperty("path").GetString());
        Assert.Equal("Folder", root.GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("baseBranch").ValueKind);
        Assert.Equal("IsolatedCopy", root.GetProperty("localChangesPolicy").GetString());
        Assert.True(root.GetProperty("available").GetBoolean());
        Assert.EndsWith("Z", root.GetProperty("createdAtUtc").GetString());
    }

    [Fact]
    public async Task Git_repository_is_detected_and_gets_the_default_branch()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var repo = GitTestHelper.InitRepository(_work.Combine("kerdos"));
        GitTestHelper.Run(repo, "branch", "develop");

        using var created = await CreateOkAsync(client, Body("Kerdos", repo));

        Assert.Equal("Repository", created.RootElement.GetProperty("kind").GetString());
        Assert.Equal("main", created.RootElement.GetProperty("baseBranch").GetString());
    }

    [Fact]
    public async Task Repository_accepts_an_explicit_base_branch_and_the_fail_policy()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var repo = GitTestHelper.InitRepository(_work.Combine("kerdos"));
        GitTestHelper.Run(repo, "branch", "develop");

        using var created = await CreateOkAsync(client, Body("Kerdos", repo, baseBranch: "develop", localChangesPolicy: "Fail"));

        Assert.Equal("develop", created.RootElement.GetProperty("baseBranch").GetString());
        Assert.Equal("Fail", created.RootElement.GetProperty("localChangesPolicy").GetString());
    }

    [Fact]
    public async Task Base_branch_that_does_not_exist_is_refused_with_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var repo = GitTestHelper.InitRepository(_work.Combine("kerdos"));

        var response = await client.PostAsJsonAsync(Url, Body("Kerdos", repo, baseBranch: "release"));

        var errors = await ValidationErrorsAsync(response);
        Assert.Contains("release", errors["Workspace.BaseBranch.NotFound"]);
        using var list = await (await client.GetAsync(Url)).ReadJsonAsync();
        Assert.Equal(0, list.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Base_branch_on_a_plain_folder_is_refused()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("Planilhas", Folder("planilhas"), baseBranch: "main"));

        var errors = await ValidationErrorsAsync(response);
        Assert.Contains("só se aplica a repositórios", errors["Workspace.BaseBranch.NotApplicable"]);
    }

    [Fact]
    public async Task Repository_without_any_commit_is_refused_with_a_clear_message()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var repo = GitTestHelper.InitRepository(_work.Combine("vazio"), commit: false);

        var response = await client.PostAsJsonAsync(Url, Body("Vazio", repo));

        var errors = await ValidationErrorsAsync(response);
        Assert.Contains("primeiro commit", errors["Workspace.Repository.NoBranches"]);
    }

    [Fact]
    public async Task Missing_git_binary_is_reported_for_a_repository_folder()
    {
        using var factory = NewFactory(services =>
            services.AddSingleton<IGitService>(new GitCliService("git-que-nao-existe")));
        using var client = await factory.CreateAuthenticatedClientAsync();
        var repo = GitTestHelper.InitRepository(_work.Combine("kerdos"));

        var response = await client.PostAsJsonAsync(Url, Body("Kerdos", repo));

        var errors = await ValidationErrorsAsync(response);
        Assert.Contains("git", errors["Git.NotInstalled"]);
    }

    [Theory]
    [InlineData("planilhas")]
    [InlineData("./planilhas")]
    [InlineData("~/planilhas")]
    public async Task Relative_path_is_refused_with_400(string path)
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("Planilhas", path));

        var errors = await ValidationErrorsAsync(response);
        Assert.Contains("caminho absoluto", errors["Workspace.Path.NotAbsolute"]);
    }

    [Fact]
    public async Task Path_that_does_not_exist_is_refused_naming_the_path()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var missing = _work.Combine("nao-existe");

        var response = await client.PostAsJsonAsync(Url, Body("Fantasma", missing));

        var errors = await ValidationErrorsAsync(response);
        Assert.Contains(missing, errors["Workspace.Path.NotFound"]);
    }

    [Fact]
    public async Task A_file_is_refused_because_it_is_not_a_folder()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var file = _work.Combine("arquivo.txt");
        File.WriteAllText(file, "x");

        var response = await client.PostAsJsonAsync(Url, Body("Arquivo", file));

        var errors = await ValidationErrorsAsync(response);
        Assert.Contains("não é uma pasta", errors["Workspace.Path.NotDirectory"]);
    }

    // ---------- pastas sensíveis (RN-P02)

    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    [Fact]
    public async Task The_whole_home_folder_is_refused()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("Casa", Home));

        var errors = await ValidationErrorsAsync(response);
        Assert.Contains("pasta pessoal inteira", errors["Workspace.Path.Sensitive"]);
    }

    [Theory]
    [InlineData("/", "raiz do sistema")]
    [InlineData("/etc", "pasta do sistema")]
    public async Task Root_and_system_folders_are_refused(string path, string reason)
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("Sistema", path));

        var errors = await ValidationErrorsAsync(response);
        Assert.Contains(reason, errors["Workspace.Path.Sensitive"]);
    }

    [Fact]
    public async Task A_folder_that_contains_the_home_is_refused()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var parentOfHome = Directory.GetParent(Home)!.FullName;

        var response = await client.PostAsJsonAsync(Url, Body("Pai", parentOfHome));

        var errors = await ValidationErrorsAsync(response);
        Assert.True(errors.ContainsKey("Workspace.Path.Sensitive"));
    }

    [Theory]
    [InlineData(".ssh")]
    [InlineData(".SSH")]
    [InlineData(".ssh/chaves")]
    [InlineData(".gnupg")]
    [InlineData(".aws")]
    [InlineData(".config/gcloud")]
    [InlineData(".claude")]
    [InlineData(".kube")]
    public async Task Credential_folders_are_refused_even_when_they_do_not_exist(string relative)
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("Credenciais", Path.Combine(Home, relative)));

        var errors = await ValidationErrorsAsync(response);
        Assert.True(errors.ContainsKey("Workspace.Path.Sensitive"), $"{relative} deveria ser sensível");
    }

    [Fact]
    public async Task The_noctua_data_folder_and_its_keys_are_refused()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var data = factory.Home.Path;
        Directory.CreateDirectory(Path.Combine(data, "keys"));

        var dataResponse = await client.PostAsJsonAsync(Url, Body("Dados", data));
        var keysResponse = await client.PostAsJsonAsync(Url, Body("Chaves", Path.Combine(data, "keys")));

        Assert.Contains("pasta de dados", (await ValidationErrorsAsync(dataResponse))["Workspace.Path.Sensitive"]);
        Assert.Contains("pasta de dados", (await ValidationErrorsAsync(keysResponse))["Workspace.Path.Sensitive"]);
    }

    [Fact]
    public async Task A_symlink_to_a_sensitive_folder_is_refused_after_resolution()
    {
        if (OperatingSystem.IsWindows()) return;
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var toData = _work.Combine("atalho-para-dados");
        var toHome = _work.Combine("atalho-para-casa");
        Directory.CreateSymbolicLink(toData, factory.Home.Path);
        Directory.CreateSymbolicLink(toHome, Home);

        var viaData = await client.PostAsJsonAsync(Url, Body("Atalho A", toData));
        var viaHome = await client.PostAsJsonAsync(Url, Body("Atalho B", toHome));

        Assert.True((await ValidationErrorsAsync(viaData)).ContainsKey("Workspace.Path.Sensitive"));
        Assert.True((await ValidationErrorsAsync(viaHome)).ContainsKey("Workspace.Path.Sensitive"));
    }

    [Fact]
    public async Task A_symlink_to_an_ordinary_folder_is_accepted_and_stores_the_real_path()
    {
        if (OperatingSystem.IsWindows()) return;
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var real = Folder("real");
        var link = _work.Combine("atalho");
        Directory.CreateSymbolicLink(link, real);

        using var created = await CreateOkAsync(client, Body("Via atalho", link));

        Assert.Equal(CanonicalOf(real), created.RootElement.GetProperty("path").GetString());
    }

    // ---------- unicidade

    [Fact]
    public async Task Repeated_name_returns_409_ignoring_case()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        using var _ = await CreateOkAsync(client, Body("Kerdos", Folder("um")));

        var response = await client.PostAsJsonAsync(Url, Body("kerdos", Folder("dois")));

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Workspace.NameInUse");
    }

    [Fact]
    public async Task The_same_folder_cannot_be_registered_twice_not_even_through_a_symlink()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = Folder("um");
        using var _ = await CreateOkAsync(client, Body("Primeiro", folder));

        var again = await client.PostAsJsonAsync(Url, Body("Segundo", folder));
        await again.AssertProblemAsync(HttpStatusCode.Conflict, "Workspace.PathInUse");

        if (OperatingSystem.IsWindows()) return;
        var link = _work.Combine("atalho");
        Directory.CreateSymbolicLink(link, folder);
        var viaLink = await client.PostAsJsonAsync(Url, Body("Terceiro", link));
        await viaLink.AssertProblemAsync(HttpStatusCode.Conflict, "Workspace.PathInUse");
    }

    [Theory]
    [InlineData("", "O nome é obrigatório.")]
    [InlineData("   ", "O nome é obrigatório.")]
    public async Task Blank_name_returns_400(string name, string message)
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body(name, Folder("x")));

        Assert.Equal(message, (await ValidationErrorsAsync(response))["request.name"]);
    }

    [Fact]
    public async Task Overlong_fields_and_an_invalid_policy_return_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var tooLong = await client.PostAsJsonAsync(Url, Body(new string('n', 101), Folder("x"), description: new string('d', 501)));
        var errors = await ValidationErrorsAsync(tooLong);
        Assert.True(errors.ContainsKey("request.name"));
        Assert.True(errors.ContainsKey("request.description"));

        var badPolicy = await client.PostAsJsonAsync(Url, Body("Ok", Folder("y"), localChangesPolicy: "Qualquer"));
        Assert.Equal(HttpStatusCode.BadRequest, badPolicy.StatusCode);
    }

    [Fact]
    public async Task Missing_path_returns_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsync(Url, new StringContent("""{"name":"Sem caminho"}""", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- disponibilidade

    [Fact]
    public async Task A_folder_removed_from_disk_shows_as_unavailable()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = Folder("some");
        using var created = await CreateOkAsync(client, Body("Vai sumir", folder));
        var id = created.RootElement.GetProperty("id").GetGuid();

        Directory.Delete(folder);

        using var detail = await (await client.GetAsync($"{Url}/{id}")).ReadJsonAsync();
        Assert.False(detail.RootElement.GetProperty("available").GetBoolean());
        using var list = await (await client.GetAsync(Url)).ReadJsonAsync();
        Assert.False(list.RootElement.GetProperty("items")[0].GetProperty("available").GetBoolean());
    }

    // ---------- consulta e listagem

    [Fact]
    public async Task Get_returns_the_workspace_and_404_for_an_unknown_id()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        using var created = await CreateOkAsync(client, Body("Planilhas", Folder("p")));
        var id = created.RootElement.GetProperty("id").GetGuid();

        var found = await client.GetAsync($"{Url}/{id}");
        var missing = await client.GetAsync($"{Url}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        await missing.AssertProblemAsync(HttpStatusCode.NotFound, "Workspace.NotFound");
    }

    [Fact]
    public async Task List_is_paginated_and_ordered_by_name()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        foreach (var name in new[] { "cereja", "Abacaxi", "banana" })
            (await CreateOkAsync(client, Body(name, Folder(name)))).Dispose();

        using var first = await (await client.GetAsync($"{Url}?page=1&pageSize=2")).ReadJsonAsync();
        using var second = await (await client.GetAsync($"{Url}?page=2&pageSize=2")).ReadJsonAsync();

        Assert.Equal(["Abacaxi", "banana"], first.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        Assert.Equal(["cereja"], second.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        Assert.Equal(3, first.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, first.RootElement.GetProperty("totalPages").GetInt32());
    }

    // ---------- edição

    [Fact]
    public async Task Update_changes_name_description_and_policy_keeping_the_same_folder()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = Folder("p");
        using var created = await CreateOkAsync(client, Body("Planilhas", folder));
        var id = created.RootElement.GetProperty("id").GetGuid();

        var response = await client.PutAsJsonAsync($"{Url}/{id}", Body("Planilhas 2026", folder, "Novas cotações", localChangesPolicy: "Fail"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.Equal("Planilhas 2026", json.RootElement.GetProperty("name").GetString());
        Assert.Equal("Novas cotações", json.RootElement.GetProperty("description").GetString());
        Assert.Equal("Fail", json.RootElement.GetProperty("localChangesPolicy").GetString());
        Assert.Equal(CanonicalOf(folder), json.RootElement.GetProperty("path").GetString());
    }

    [Fact]
    public async Task Update_without_a_policy_keeps_the_current_one()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var repo = GitTestHelper.InitRepository(_work.Combine("kerdos"));
        using var created = await CreateOkAsync(client, Body("Kerdos", repo, localChangesPolicy: "Fail"));
        var id = created.RootElement.GetProperty("id").GetGuid();

        var response = await client.PutAsJsonAsync($"{Url}/{id}", Body("Kerdos renomeado", repo));

        using var json = await response.ReadJsonAsync();
        Assert.Equal("Fail", json.RootElement.GetProperty("localChangesPolicy").GetString());
        Assert.Equal("Kerdos renomeado", json.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Update_can_move_a_workspace_to_a_repository_and_back_to_a_plain_folder()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        using var created = await CreateOkAsync(client, Body("Projeto", Folder("p")));
        var id = created.RootElement.GetProperty("id").GetGuid();
        var repo = GitTestHelper.InitRepository(_work.Combine("repo"));

        using var toRepo = await (await client.PutAsJsonAsync($"{Url}/{id}", Body("Projeto", repo))).ReadJsonAsync();
        Assert.Equal("Repository", toRepo.RootElement.GetProperty("kind").GetString());
        Assert.Equal("main", toRepo.RootElement.GetProperty("baseBranch").GetString());

        using var toFolder = await (await client.PutAsJsonAsync($"{Url}/{id}", Body("Projeto", Folder("outra")))).ReadJsonAsync();
        Assert.Equal("Folder", toFolder.RootElement.GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, toFolder.RootElement.GetProperty("baseBranch").ValueKind);
    }

    [Fact]
    public async Task Update_to_a_sensitive_folder_is_refused_and_keeps_the_old_one()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = Folder("p");
        using var created = await CreateOkAsync(client, Body("Planilhas", folder));
        var id = created.RootElement.GetProperty("id").GetGuid();

        var response = await client.PutAsJsonAsync($"{Url}/{id}", Body("Planilhas", Path.Combine(Home, ".ssh")));

        Assert.True((await ValidationErrorsAsync(response)).ContainsKey("Workspace.Path.Sensitive"));
        using var current = await (await client.GetAsync($"{Url}/{id}")).ReadJsonAsync();
        Assert.Equal(CanonicalOf(folder), current.RootElement.GetProperty("path").GetString());
    }

    [Fact]
    public async Task Update_cannot_take_the_name_or_folder_of_another_workspace()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var otherFolder = Folder("outro");
        using var other = await CreateOkAsync(client, Body("Outro", otherFolder));
        using var mine = await CreateOkAsync(client, Body("Meu", Folder("meu")));
        var id = mine.RootElement.GetProperty("id").GetGuid();

        var nameClash = await client.PutAsJsonAsync($"{Url}/{id}", Body("OUTRO", Folder("meu")));
        var pathClash = await client.PutAsJsonAsync($"{Url}/{id}", Body("Meu", otherFolder));

        await nameClash.AssertProblemAsync(HttpStatusCode.Conflict, "Workspace.NameInUse");
        await pathClash.AssertProblemAsync(HttpStatusCode.Conflict, "Workspace.PathInUse");
    }

    [Fact]
    public async Task Update_can_repoint_an_unavailable_workspace_to_a_new_folder()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var old = Folder("antiga");
        using var created = await CreateOkAsync(client, Body("Projeto", old));
        var id = created.RootElement.GetProperty("id").GetGuid();
        Directory.Delete(old);

        using var fixedUp = await (await client.PutAsJsonAsync($"{Url}/{id}", Body("Projeto", Folder("nova")))).ReadJsonAsync();

        Assert.True(fixedUp.RootElement.GetProperty("available").GetBoolean());
    }

    [Fact]
    public async Task Update_of_an_unknown_workspace_returns_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync($"{Url}/{Guid.NewGuid()}", Body("X", Folder("x")));

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "Workspace.NotFound");
    }

    // ---------- exclusão

    [Fact]
    public async Task Delete_removes_the_workspace_but_never_touches_the_folder()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = Folder("p");
        File.WriteAllText(Path.Combine(folder, "importante.txt"), "x");
        using var created = await CreateOkAsync(client, Body("Planilhas", folder));
        var id = created.RootElement.GetProperty("id").GetGuid();

        var deleted = await client.DeleteAsync($"{Url}/{id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Url}/{id}")).StatusCode);
        Assert.True(File.Exists(Path.Combine(folder, "importante.txt")));
    }

    [Fact]
    public async Task Delete_of_an_unknown_workspace_returns_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"{Url}/{Guid.NewGuid()}");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "Workspace.NotFound");
    }

    [Fact]
    public async Task Delete_is_refused_with_409_naming_the_active_automations_that_use_it()
    {
        using var factory = NewFactory(services => services.AddSingleton<IWorkspaceUsageChecker>(
            new FakeWorkspaceUsageChecker("Novas features do Kerdos", "Pesquisa diária")));
        using var client = await factory.CreateAuthenticatedClientAsync();
        using var created = await CreateOkAsync(client, Body("Kerdos", Folder("k")));
        var id = created.RootElement.GetProperty("id").GetGuid();

        var response = await client.DeleteAsync($"{Url}/{id}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Workspace.InUse");
        using var problem = await response.ReadJsonAsync();
        var detail = problem.RootElement.GetProperty("detail").GetString()!;
        Assert.Contains("Novas features do Kerdos", detail);
        Assert.Contains("Pesquisa diária", detail);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Url}/{id}")).StatusCode);
    }

    // ---------- acesso

    [Fact]
    public async Task Every_workspace_route_requires_the_token()
    {
        using var factory = NewFactory();
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Url}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Url, Body("X", Folder("x")))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync($"{Url}/{id}", Body("X", Folder("x")))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync($"{Url}/{id}")).StatusCode);
    }
}
