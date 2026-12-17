namespace Editalize.Modules.Identity.Application;

public interface IDisposableDomainList
{
    bool Matches(string host);
}
