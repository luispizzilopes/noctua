using System.Text;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Infrastructure.Services.Secrets;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SecretAggregate = ExtendFile.Noctua.Domain.Modules.Secret.Aggregates.Secret;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Cofre completo (repositório, protetor, mascarador e resolvedor) com SQLite e chaves reais.</summary>
public class SecretVaultTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly DataProtectionSecretProtector _protector;
    private string DatabasePath => _temp.Combine("noctua.db");

    public SecretVaultTests()
    {
        _protector = ProtectorFor("chaves");
    }

    public void Dispose() => _temp.Dispose();

    private DataProtectionSecretProtector ProtectorFor(string keysFolder)
        => new(DataProtectionProvider.Create(new DirectoryInfo(_temp.Combine(keysFolder))));

    private SecretAggregate NewSecret(string name, string plaintext, ISecretProtector? protector = null)
        => SecretAggregate.Create(name, (protector ?? _protector).Protect(plaintext), null, FakeClock.DefaultNow).Value;

    [Fact]
    public async Task Database_files_never_contain_the_plaintext()
    {
        const string plaintext = "VALOR-EM-TEXTO-PURO-9f3a";
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        await unitOfWork.SecretRepository.AddAsync(NewSecret("SHEETS_TOKEN", plaintext));
        await unitOfWork.CommitAsync();

        var stored = await context.Database.SqlQueryRaw<string>("SELECT EncryptedValue AS Value FROM Secrets").SingleAsync();
        Assert.DoesNotContain(plaintext, stored);

        // Fecha as conexões para o SQLite soltar o arquivo antes de ler os bytes brutos.
        await context.DisposeAsync();
        SqliteConnection.ClearAllPools();

        var needle = Encoding.UTF8.GetBytes(plaintext);
        foreach (var file in Directory.GetFiles(_temp.Path, "noctua.db*"))
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            Assert.True(memory.ToArray().AsSpan().IndexOf(needle) < 0, $"Texto puro em {Path.GetFileName(file)}");
        }
    }

    [Fact]
    public async Task Name_is_unique_and_lookup_by_names_returns_only_what_exists()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        await unitOfWork.SecretRepository.AddAsync(NewSecret("A_TOKEN", "a"));
        await unitOfWork.SecretRepository.AddAsync(NewSecret("B_TOKEN", "b"));
        await unitOfWork.CommitAsync();

        var found = await unitOfWork.SecretRepository.GetByNamesAsync(["B_TOKEN", "NAO_EXISTE"]);
        Assert.Equal(["B_TOKEN"], found.Select(s => s.Name));
        Assert.True(await unitOfWork.SecretRepository.ExistsByNameAsync("A_TOKEN"));
        Assert.False(await unitOfWork.SecretRepository.ExistsByNameAsync("a_token"));

        await unitOfWork.SecretRepository.AddAsync(NewSecret("A_TOKEN", "duplicado"));
        await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.CommitAsync());
        await context.DisposeAsync();
    }

    [Fact]
    public async Task List_is_ordered_by_name_and_paginated()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        foreach (var name in new[] { "C_TOKEN", "A_TOKEN", "B_TOKEN" })
            await unitOfWork.SecretRepository.AddAsync(NewSecret(name, "x"));
        await unitOfWork.CommitAsync();

        var page = await unitOfWork.SecretRepository.ListAsync(new PaginationParams { Page = 2, PageSize = 2 });

        Assert.Equal(["C_TOKEN"], page.Items.Select(s => s.Name));
        Assert.Equal(3, page.TotalCount);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Masker_hides_every_readable_secret_and_ignores_unreadable_ones()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        await unitOfWork.SecretRepository.AddAsync(NewSecret("SHEETS_TOKEN", "token-da-planilha"));
        await unitOfWork.SecretRepository.AddAsync(NewSecret("GITHUB_TOKEN", "ghp_XYZ"));
        await unitOfWork.SecretRepository.AddAsync(NewSecret("OUTRA_MAQUINA", "veio-de-outra-maquina", ProtectorFor("outra-maquina")));
        await unitOfWork.CommitAsync();

        var masker = await new SecretMaskerFactory(unitOfWork, _protector).CreateAsync();

        Assert.Equal("a •••• b •••• c veio-de-outra-maquina",
            masker.Mask("a token-da-planilha b ghp_XYZ c veio-de-outra-maquina"));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Masker_of_an_empty_vault_changes_nothing()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);

        var masker = await new SecretMaskerFactory(unitOfWork, _protector).CreateAsync();

        Assert.Equal("texto", masker.Mask("texto"));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Resolver_returns_the_current_values_by_name()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        await unitOfWork.SecretRepository.AddAsync(NewSecret("SHEETS_TOKEN", "abc"));
        await unitOfWork.SecretRepository.AddAsync(NewSecret("GITHUB_TOKEN", "def"));
        await unitOfWork.CommitAsync();

        var result = await new SecretResolver(unitOfWork, _protector).ResolveAsync(["SHEETS_TOKEN", "SHEETS_TOKEN"]);

        Assert.False(result.IsError);
        var values = Assert.Single(result.Value);
        Assert.Equal("SHEETS_TOKEN", values.Key);
        Assert.Equal("abc", values.Value);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Resolver_fails_with_a_configuration_error_that_names_the_missing_secret()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        await unitOfWork.SecretRepository.AddAsync(NewSecret("SHEETS_TOKEN", "abc"));
        await unitOfWork.CommitAsync();

        var result = await new SecretResolver(unitOfWork, _protector).ResolveAsync(["SHEETS_TOKEN", "NAO_EXISTE", "OUTRO_FALTANDO"]);

        Assert.True(result.IsError);
        Assert.Equal(2, result.Errors.Count);
        Assert.All(result.Errors, e => Assert.Equal("Secret.ReferenceNotFound", e.Code));
        Assert.Contains(result.Errors, e => e.Description.Contains("NAO_EXISTE"));
        Assert.Contains(result.Errors, e => e.Description.Contains("OUTRO_FALTANDO"));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Resolver_reports_a_secret_it_cannot_decrypt()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        await unitOfWork.SecretRepository.AddAsync(NewSecret("OUTRA_MAQUINA", "x", ProtectorFor("outra-maquina")));
        await unitOfWork.CommitAsync();

        var result = await new SecretResolver(unitOfWork, _protector).ResolveAsync(["OUTRA_MAQUINA"]);

        var error = Assert.Single(result.Errors);
        Assert.Equal("Secret.Unreadable", error.Code);
        Assert.Contains("OUTRA_MAQUINA", error.Description);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Resolver_reads_the_vault_every_time_so_a_replaced_value_is_used_next()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var secret = NewSecret("SHEETS_TOKEN", "antigo");
        await unitOfWork.SecretRepository.AddAsync(secret);
        await unitOfWork.CommitAsync();
        var resolver = new SecretResolver(unitOfWork, _protector);

        Assert.Equal("antigo", (await resolver.ResolveAsync(["SHEETS_TOKEN"])).Value["SHEETS_TOKEN"]);

        secret.ReplaceValue(_protector.Protect("novo"), FakeClock.DefaultNow.AddMinutes(5));
        await unitOfWork.CommitAsync();

        Assert.Equal("novo", (await resolver.ResolveAsync(["SHEETS_TOKEN"])).Value["SHEETS_TOKEN"]);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Resolving_no_names_is_an_empty_success()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);

        var result = await new SecretResolver(unitOfWork, _protector).ResolveAsync([]);

        Assert.False(result.IsError);
        Assert.Empty(result.Value);
        await context.DisposeAsync();
    }
}
