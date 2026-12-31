using System.Diagnostics.CodeAnalysis;
using IssueTracker.Persistence;
using IssueTracker.WebAot.Components;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
AddBlazorServer(builder.Services);

// Shared, repo-relative SQLite database so every host reads/writes the same data.
var connectionString = builder.Configuration.GetConnectionString("IssueTracker") ?? "Data Source={SharedDataDir}/issues.db";

// Handler registration lives in the Application layer; behavior policy is a host decision.
// This host uses the typed registration path (explicit features + typed handler overloads)
// instead of assembly scanning, so Vertically composition is trim- and AOT-compatible.
builder.Services.AddIssueTrackerApplicationTyped(behaviors => behaviors
    .AddExceptionToResult()
    .AddLogging()
    .AddValidation());
builder.Services.AddIssueTrackerPersistence(connectionString);

var app = builder.Build();

// Apply migrations (and deterministic seed) on startup — sample convenience.
// NOTE: Don't do this in production, use a proper migration strategy.
await app.Services.MigrateIssueTrackerAsync();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
   .AddInteractiveServerRenderMode();

app.Run();

// Blazor Server is not trim-compatible, so these calls warn (IL2026). The project keeps the Blazor
// assemblies whole with TrimmerRootAssembly, so the warning is suppressed here only, leaving any
// other IL2026, such as one from Vertically, visible.
[UnconditionalSuppressMessage(
    "Trimming",
    "IL2026",
    Justification = "Blazor Server isn't trim-safe; its assemblies are kept whole with TrimmerRootAssembly.")]
static void AddBlazorServer(IServiceCollection services) =>
    services.AddRazorComponents()
            .AddInteractiveServerComponents();
