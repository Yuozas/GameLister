namespace GameLister.Core.Secrets;

public interface ISecretStore
{
    /// <summary>Returns <see cref="AppSecrets.Empty"/> when no file exists yet.</summary>
    AppSecrets Load();

    void Save(AppSecrets secrets);
}
