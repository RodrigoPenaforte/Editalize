using Editalize.Modules.Audit.Infrastructure;
using Editalize.Modules.Concursos.Infrastructure;
using Editalize.Modules.Documents.Infrastructure;
using Editalize.Modules.Flashcards.Infrastructure;
using Editalize.Modules.Identity.Infrastructure;
using Editalize.Modules.Subscription.Infrastructure;
using Editalize.Shared.Kernel;

namespace Editalize.Modules.Tests;

public class ModuleRegistrationTests
{
    [Fact]
    public void Connection_string_name_matches_the_development_database()
    {
        Assert.Equal("EditalizeDb", ConnectionStrings.EditalizeDb);
    }

    [Theory]
    [InlineData(typeof(IdentityModule), "identity")]
    [InlineData(typeof(ConcursosModule), "concursos")]
    [InlineData(typeof(DocumentsModule), "documents")]
    [InlineData(typeof(FlashcardsModule), "flashcards")]
    [InlineData(typeof(SubscriptionModule), "subscription")]
    [InlineData(typeof(AuditModule), "audit")]
    public void Each_module_owns_its_sql_server_schema(Type module, string schema)
    {
        var value = module.GetField("Schema")?.GetRawConstantValue();

        Assert.Equal(schema, value);
    }
}
