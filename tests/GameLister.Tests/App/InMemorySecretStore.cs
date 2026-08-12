using GameLister.Core.Secrets;

namespace GameLister.Tests.App;

/// <summary>
/// Keeps shell tests off DPAPI, so they would also run on a non-Windows agent.
/// </summary>
internal sealed class InMemorySecretStore : ISecretStore
{
    private AppSecrets _secrets = AppSecrets.Empty;

    public AppSecrets Load() => _secrets;

    public void Save(AppSecrets secrets) => _secrets = secrets;
}
