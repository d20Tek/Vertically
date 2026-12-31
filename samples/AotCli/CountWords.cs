using D20Tek.Functional;
using D20Tek.Vertically;

namespace AotCli;

/// <summary>
/// Vertical slice that counts the words in a message. The feature is <c>partial</c> and has no
/// <c>Register</c> method: the D20Tek.Vertically.Generators source generator writes it, registering
/// the private handler and validator with typed calls that need no reflection under native AOT.
/// </summary>
public sealed partial class CountWords : IFeature
{
    public sealed record Query(string Text) : IQuery<int>;

    private sealed class Validator : IValidator<Query>
    {
        public ValidationErrors Validate(Query input)
        {
            var errors = ValidationErrors.Create();
            errors.AddIfError(() => input.Text.Length > 1_000, nameof(Query.Text), "The text is too long to count.");
            return errors;
        }
    }

    private sealed class Handler : IQueryHandler<Query, int>
    {
        public Task<Result<int>> HandleAsync(Query query, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<int>.Success(
                query.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length));
    }
}
