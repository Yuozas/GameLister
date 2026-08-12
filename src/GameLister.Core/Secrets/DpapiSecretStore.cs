using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;
using GameLister.Core.Storage;

namespace GameLister.Core.Secrets;

/// <summary>
/// Stores secrets encrypted with Windows DPAPI under the current user.
/// </summary>
/// <remarks>
/// v2.1 kept the Steam API key in plaintext next to the exe. An Epic refresh token is
/// considerably more sensitive than an API key — it grants access to the account — so
/// nothing here is written unencrypted.
/// Consequence by design: the data is bound to this Windows user on this machine.
/// Copying the folder elsewhere loses the secrets and requires re-authentication, which
/// is the correct behaviour if the folder is ever copied off the machine.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class DpapiSecretStore : ISecretStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    private readonly string _path;

    public DpapiSecretStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public DpapiSecretStore() : this(AppPaths.SecretsFile)
    {
    }

    public AppSecrets Load()
    {
        if (!File.Exists(_path)) return AppSecrets.Empty;

        try
        {
            var protectedBytes = File.ReadAllBytes(_path);
            var plainBytes = ProtectedData.Unprotect(
                protectedBytes, optionalEntropy: null, scope: DataProtectionScope.CurrentUser);

            return JsonSerializer.Deserialize<AppSecrets>(plainBytes, Options) ?? AppSecrets.Empty;
        }
        catch (CryptographicException exception)
        {
            throw new LibraryStorageException(
                $"'{_path}' could not be decrypted. It was most likely created by a different " +
                "Windows user or on a different machine. Delete it and re-authenticate.",
                exception);
        }
    }

    public void Save(AppSecrets secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var plainBytes = JsonSerializer.SerializeToUtf8Bytes(secrets, Options);
        var protectedBytes = ProtectedData.Protect(
            plainBytes, optionalEntropy: null, scope: DataProtectionScope.CurrentUser);

        var temporary = _path + ".tmp";

        try
        {
            File.WriteAllBytes(temporary, protectedBytes);
            File.Move(temporary, _path, overwrite: true);
        }
        catch
        {
            if (File.Exists(temporary)) File.Delete(temporary);
            throw;
        }
    }
}
