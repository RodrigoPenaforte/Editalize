namespace Editalize.Modules.Identity.Application;

public interface IMfaService
{
    Task<MfaSetup?> StartSetupAsync(Guid userId, CancellationToken cancellationToken);

    Task<MfaActivation?> ConfirmSetupAsync(Guid userId, string code, string? sessionToken, ClientContext client, CancellationToken cancellationToken);

    Task<AuthOutcome> CompleteLoginAsync(string code, bool recoveryCode, ClientContext client, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>?> RegenerateRecoveryCodesAsync(Guid userId, string code, CancellationToken cancellationToken);

    Task<bool> DisableAsync(Guid userId, string password, string code, string? sessionToken, ClientContext client, CancellationToken cancellationToken);
}
