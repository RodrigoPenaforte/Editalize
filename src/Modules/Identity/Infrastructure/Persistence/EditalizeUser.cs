using Microsoft.AspNetCore.Identity;

namespace Editalize.Modules.Identity.Infrastructure.Persistence;

public sealed class EditalizeUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? SuspendedAt { get; set; }
}
