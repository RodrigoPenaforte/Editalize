using Editalize.Modules.Identity.Application;
using Editalize.Modules.Identity.Domain;
using Editalize.Modules.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Editalize.Api.Accounts;

public static class OwnerBootstrap
{
    public static async Task<int> RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        var email = configuration["Owner:Email"]?.Trim();
        var password = configuration["Owner:Password"];
        var name = configuration["Owner:Name"]?.Trim();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(name))
        {
            Console.Error.WriteLine("Defina Owner:Email, Owner:Password e Owner:Name em user-secrets ou variáveis de ambiente.");
            return 1;
        }

        var users = services.GetRequiredService<UserManager<EditalizeUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var accounts = services.GetRequiredService<INewAccountStep>();
        var audit = services.GetRequiredService<ISecurityAudit>();
        var db = services.GetRequiredService<IdentityDbContext>();

        if (!await roles.RoleExistsAsync(Roles.Owner))
        {
            await roles.CreateAsync(new IdentityRole<Guid> { Name = Roles.Owner });
        }

        if (!await roles.RoleExistsAsync(Roles.Student))
        {
            await roles.CreateAsync(new IdentityRole<Guid> { Name = Roles.Student });
        }

        if ((await users.GetUsersInRoleAsync(Roles.Owner)).Count > 0)
        {
            await audit.RecordAsync(null, "owner.create", "owner", "refused", cancellationToken);
            Console.Error.WriteLine("Já existe um proprietário. A criação foi recusada.");
            return 1;
        }

        var user = new EditalizeUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = name,
            EmailConfirmed = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            Console.Error.WriteLine("Não foi possível criar o proprietário. A senha precisa atender à política da aplicação.");
            return 1;
        }

        await users.AddToRoleAsync(user, Roles.Owner);
        await accounts.OnCreatedAsync(user.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await audit.RecordAsync(user.Id, "owner.create", "owner", "success", cancellationToken);
        Console.WriteLine("Proprietário criado. Configure o MFA no primeiro acesso.");
        return 0;
    }
}
