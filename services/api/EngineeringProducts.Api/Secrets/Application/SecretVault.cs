using System.Security.Cryptography;
using System.Text;

namespace EngineeringProducts.Api.Secrets.Application;

public sealed record ProtectedSecret(string Ciphertext, string Nonce, string AuthenticationTag, int KeyVersion);

/// <summary>Encrypts tenant secrets with AES-256-GCM. The key must come from deployment secret configuration.</summary>
public sealed class SecretVault
{
    private readonly byte[]? _key;

    public SecretVault(IConfiguration configuration)
    {
        var configured = configuration["Secrets:EncryptionKey"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            try
            {
                var key = Convert.FromBase64String(configured);
                if (key.Length == 32)
                    _key = key;
            }
            catch (FormatException)
            {
                // Keep the vault unavailable; never fall back to plaintext or a predictable key.
            }
        }
    }

    public bool IsConfigured => _key is { Length: 32 };

    public ProtectedSecret Protect(Guid tenantId, Guid secretId, string plaintext)
    {
        var key = _key ?? throw new InvalidOperationException("Secrets:EncryptionKey must be configured as a base64-encoded 32-byte key.");
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[16];
        try
        {
            using var aes = new AesGcm(key, tag.Length);
            aes.Encrypt(nonce, plaintextBytes, ciphertext, tag, AssociatedData(tenantId, secretId));
            return new ProtectedSecret(Convert.ToBase64String(ciphertext), Convert.ToBase64String(nonce), Convert.ToBase64String(tag), 1);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
        }
    }

    public string Unprotect(Guid tenantId, Guid secretId, ProtectedSecret protectedSecret)
    {
        var key = _key ?? throw new InvalidOperationException("Secrets:EncryptionKey is not configured.");
        if (protectedSecret.KeyVersion != 1)
            throw new CryptographicException("Unsupported secret key version.");
        var nonce = Convert.FromBase64String(protectedSecret.Nonce);
        var ciphertext = Convert.FromBase64String(protectedSecret.Ciphertext);
        var tag = Convert.FromBase64String(protectedSecret.AuthenticationTag);
        if (nonce.Length != 12 || tag.Length != 16)
            throw new CryptographicException("Secret envelope is invalid.");
        var plaintext = new byte[ciphertext.Length];
        using var aes = new AesGcm(key, tag.Length);
        aes.Decrypt(nonce, ciphertext, tag, plaintext, AssociatedData(tenantId, secretId));
        try { return Encoding.UTF8.GetString(plaintext); }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }

    public void Dispose()
    {
        if (_key is not null)
            CryptographicOperations.ZeroMemory(_key);
    }

    private static byte[] AssociatedData(Guid tenantId, Guid secretId) =>
        Encoding.UTF8.GetBytes($"engineering-platform-secret:v1:{tenantId:N}:{secretId:N}");
}