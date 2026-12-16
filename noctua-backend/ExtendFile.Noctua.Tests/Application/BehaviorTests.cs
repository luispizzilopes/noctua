using ErrorOr;
using ExtendFile.Noctua.Application.Behaviors;
using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Tests.Support;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Tests.Application;

public class BehaviorTests
{
    public record RenameCommand(string Name) : IRequest<ErrorOr<Success>>;

    private sealed class RenameCommandValidator : AbstractValidator<RenameCommand>
    {
        public RenameCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("O nome é obrigatório.");
            RuleFor(x => x.Name).MaximumLength(5).WithMessage("O nome deve ter no máximo 5 caracteres.");
        }
    }

    [Fact]
    public async Task Validation_returns_every_field_error_without_calling_handler()
    {
        var behavior = new ValidationBehavior<RenameCommand, ErrorOr<Success>>([new RenameCommandValidator()]);
        var called = false;

        var result = await behavior.Handle(new RenameCommand(""), _ =>
        {
            called = true;
            return Task.FromResult<ErrorOr<Success>>(Result.Success);
        }, CancellationToken.None);

        Assert.False(called);
        var error = Assert.Single(result.Errors);
        Assert.Equal(ErrorType.Validation, error.Type);
        Assert.Equal("name", error.Code);
        Assert.Equal("O nome é obrigatório.", error.Description);
    }

    [Fact]
    public async Task Validation_passes_through_when_valid()
    {
        var behavior = new ValidationBehavior<RenameCommand, ErrorOr<Success>>([new RenameCommandValidator()]);

        var result = await behavior.Handle(new RenameCommand("ok"),
            _ => Task.FromResult<ErrorOr<Success>>(Result.Success), CancellationToken.None);

        Assert.False(result.IsError);
    }

    [Fact]
    public async Task Retry_repeats_after_concurrency_conflict()
    {
        var behavior = new RetryOnConcurrencyBehavior<RenameCommand, ErrorOr<Success>>();
        var attempts = 0;

        var result = await behavior.Handle(new RenameCommand("ok"), _ =>
        {
            attempts++;
            if (attempts < 3)
                throw new ConcurrencyConflictException("conflito", new InvalidOperationException());
            return Task.FromResult<ErrorOr<Success>>(Result.Success);
        }, CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task Retry_returns_conflict_after_three_retries()
    {
        var behavior = new RetryOnConcurrencyBehavior<RenameCommand, ErrorOr<Success>>();
        var attempts = 0;

        var result = await behavior.Handle(new RenameCommand("ok"), _ =>
        {
            attempts++;
            throw new ConcurrencyConflictException("conflito", new InvalidOperationException());
        }, CancellationToken.None);

        Assert.Equal(1 + RetryOnConcurrencyBehavior<RenameCommand, ErrorOr<Success>>.MaxRetries, attempts);
        Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
        Assert.Equal(RetryOnConcurrencyBehavior<RenameCommand, ErrorOr<Success>>.ConflictCode, result.FirstError.Code);
    }

    [Fact]
    public async Task Retry_reapplies_operation_over_refreshed_state_in_real_sqlite()
    {
        using var temp = new TempDirectory();
        var databasePath = temp.Combine("noctua.db");
        var (seed, seedUnitOfWork, _) = TestFactories.UnitOfWork(databasePath);
        seed.TestAggregates.Add(TestFactories.Aggregate("Original"));
        await seedUnitOfWork.CommitAsync();
        await seed.DisposeAsync();

        var (context, unitOfWork, _) = TestFactories.UnitOfWork(databasePath);
        var behavior = new RetryOnConcurrencyBehavior<RenameCommand, ErrorOr<Success>>();
        var attempts = 0;

        var result = await behavior.Handle(new RenameCommand("Final"), async _ =>
        {
            attempts++;
            var aggregate = await context.TestAggregates.SingleAsync();

            if (attempts == 1)
            {
                // Outra operação grava o mesmo agregado entre a leitura e o commit.
                var (other, otherUnitOfWork, _) = TestFactories.UnitOfWork(databasePath);
                (await other.TestAggregates.SingleAsync()).Rename("Concorrente");
                await otherUnitOfWork.CommitAsync();
                await other.DisposeAsync();
            }

            aggregate.Rename($"{aggregate.Name} → Final");
            await unitOfWork.CommitAsync();
            return Result.Success;
        }, CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal(2, attempts);
        await using var reader = TestDbContext.Create(databasePath);
        Assert.Equal("Concorrente → Final", (await reader.TestAggregates.SingleAsync()).Name);
        await context.DisposeAsync();
    }
}
