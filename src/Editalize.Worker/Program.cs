using Editalize.Modules.Audit.Infrastructure;
using Editalize.Modules.Concursos.Infrastructure;
using Editalize.Modules.Documents.Infrastructure;
using Editalize.Modules.Flashcards.Infrastructure;
using Editalize.Modules.Identity.Infrastructure;
using Editalize.Modules.Subscription.Infrastructure;
using Editalize.Worker;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);

    builder.Services.AddSerilog((services, configuration) => configuration
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    builder.Services.AddIdentityPersistence(builder.Configuration);
    builder.Services.AddConcursosModule(builder.Configuration);
    builder.Services.AddDocumentsModule(builder.Configuration);
    builder.Services.AddFlashcardsModule(builder.Configuration);
    builder.Services.AddSubscriptionModule(builder.Configuration);
    builder.Services.AddAuditModule(builder.Configuration);
    builder.Services.AddHostedService<Worker>();

    var host = builder.Build();
    host.Run();
}
catch (Exception exception)
{
    Log.Fatal(exception, "O worker encerrou durante a inicialização.");
    throw;
}
finally
{
    Log.CloseAndFlush();
}
