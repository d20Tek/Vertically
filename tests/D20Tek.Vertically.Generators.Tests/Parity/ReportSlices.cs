namespace D20Tek.Vertically.Generators.Tests.Parity.Reports;

[ExcludeFromCodeCoverage]
public sealed record ExportReport(int Id) : ICommand<string[]>;

[ExcludeFromCodeCoverage]
public sealed record ListReports(string? Filter) : IQuery<List<string?>>;

[ExcludeFromCodeCoverage]
public sealed record ReportSummary(int Id) : IQuery<(int Count, string? Title)>;

/// <summary>One class with several contracts.</summary>
[ExcludeFromCodeCoverage]
public sealed class ReportService : ICommandHandler<ExportReport, string[]>, IQueryHandler<ListReports, List<string?>>, IValidator<ExportReport>
{
    public Task<Result<string[]>> HandleAsync(ExportReport command, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<string[]>.Success([]));

    public Task<Result<List<string?>>> HandleAsync(ListReports query, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<List<string?>>.Success([]));

    public ValidationErrors Validate(ExportReport input) => ValidationErrors.Create();
}

/// <summary>A record handler with a tuple result.</summary>
[ExcludeFromCodeCoverage]
public sealed record ReportSummaryHandler : IQueryHandler<ReportSummary, (int Count, string? Title)>
{
    public Task<Result<(int Count, string? Title)>> HandleAsync(ReportSummary query, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<(int Count, string? Title)>.Success((0, null)));
}

/// <summary>Skipped by both paths: abstract.</summary>
[ExcludeFromCodeCoverage]
public abstract class ReportHandlerBase : ICommandHandler<ExportReport, string[]>
{
    public Task<Result<string[]>> HandleAsync(ExportReport command, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<string[]>.Success([]));
}

/// <summary>Skipped by both paths: open generic.</summary>
[ExcludeFromCodeCoverage]
public sealed class OpenReportHandler<T> : ICommandHandler<ExportReport, string[]>
{
    public Task<Result<string[]>> HandleAsync(ExportReport command, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<string[]>.Success([]));
}

/// <summary>Skipped by both paths: nested in a generic type.</summary>
[ExcludeFromCodeCoverage]
public static class ReportContainer<T>
{
    public sealed class Handler : ICommandHandler<ExportReport, string[]>
    {
        public Task<Result<string[]>> HandleAsync(ExportReport command, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<string[]>.Success([]));
    }
}

/// <summary>Skipped by both paths: excluded.</summary>
[ExcludeFromCodeCoverage]
[ExcludeFromRegistration]
public sealed class ExcludedReportHandler : ICommandHandler<ExportReport, string[]>
{
    public Task<Result<string[]>> HandleAsync(ExportReport command, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<string[]>.Success([]));
}
