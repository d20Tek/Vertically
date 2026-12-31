using AotCli;
using D20Tek.Functional;
using D20Tek.Vertically;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddVertically(builder =>
{
    builder.AddAotCliSlices();
    builder.Behaviors.AddExceptionToResult()
                     .AddAudit()
                     .AddValidation();
});

using var provider = services.BuildServiceProvider(new ServiceProviderOptions
{
    ValidateOnBuild = true,
    ValidateScopes = true,
});
using var scope = provider.CreateScope();
var printMessage = scope.ServiceProvider.GetRequiredService<ICommandHandler<PrintMessage.Command, string>>();
var countWords = scope.ServiceProvider.GetRequiredService<IQueryHandler<CountWords.Query, int>>();

var message = args.Length > 0 ? string.Join(' ', args) : "Hello from a native AOT Vertically CLI!";
var printed = await printMessage.HandleAsync(new PrintMessage.Command(message));
var counted = await countWords.HandleAsync(new CountWords.Query(message));

return Report("print", printed) + Report("count", counted) == 0 ? 0 : 1;

static int Report<T>(string name, Result<T> result) where T : notnull =>
    result.Match(
        value =>
        {
            Console.WriteLine($"[{name}] success: {value}");
            return 0;
        },
        errors =>
        {
            foreach (var error in errors)
            {
                Console.WriteLine($"[{name}] failure: {error.Code} - {error.Message}");
            }
            return 1;
        });
