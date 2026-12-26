using System.Security.Cryptography;
using System.Text;

namespace BillingManagementSystem.Api.Services
{
    /// <summary>
    /// Encrypts shops' payment gateway secrets before they are stored (AES-256-GCM).
    ///
    /// The key comes from configuration <c>Payments:EncryptionKey</c>: 32 random bytes, base64.
    /// Each server sets its own in appsettings.json (not in git). If the key is lost, saved
    /// secrets cannot be read and every shop has to enter its keys again, so DevOps must back
    /// it up. Generate one with: <c>openssl rand -base64 32</c>.
    /// </summary>
    public class PaymentSecretProtector
    {
        private const string Prefix = "v1:";
        private const int NonceSize = 12;
        private const int TagSize = 16;

        private readonly byte[]? _key;

        public PaymentSecretProtector(IConfiguration config)
        {
            var raw = config["Payments:EncryptionKey"];
            if (string.IsNullOrWhiteSpace(raw)) return;
            try
            {
                var key = Convert.FromBase64String(raw.Trim());
                if (key.Length == 32) _key = key;
            }
            catch (FormatException)
            {
                // Left unset: IsConfigured stays false and saving keys is refused.
            }
        }

        /// <summary>False when the server has no valid encryption key; shops cannot connect payments then.</summary>
        public bool IsConfigured => _key != null;

        public string Protect(string plain)
        {
            var key = _key ?? throw new InvalidOperationException("Payments:EncryptionKey is not configured.");
            var nonce = RandomNumberGenerator.GetBytes(NonceSize);
            var plainBytes = Encoding.UTF8.GetBytes(plain);
            var cipher = new byte[plainBytes.Length];
            var tag = new byte[TagSize];
            using (var aes = new AesGcm(key, TagSize))
                aes.Encrypt(nonce, plainBytes, cipher, tag);

            var packed = new byte[NonceSize + cipher.Length + TagSize];
            nonce.CopyTo(packed, 0);
            cipher.CopyTo(packed, NonceSize);
            tag.CopyTo(packed, NonceSize + cipher.Length);
            return Prefix + Convert.ToBase64String(packed);
        }

        /// <summary>Returns null when the value can't be decrypted (wrong or changed server key).</summary>
        public string? Unprotect(string stored)
        {
            if (_key == null || !stored.StartsWith(Prefix)) return null;
            try
            {
                var packed = Convert.FromBase64String(stored[Prefix.Length..]);
                if (packed.Length < NonceSize + TagSize) return null;
                var nonce = packed.AsSpan(0, NonceSize);
                var cipher = packed.AsSpan(NonceSize, packed.Length - NonceSize - TagSize);
                var tag = packed.AsSpan(packed.Length - TagSize);
                var plain = new byte[cipher.Length];
                using (var aes = new AesGcm(_key, TagSize))
                    aes.Decrypt(nonce, cipher, tag, plain);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception e) when (e is FormatException or CryptographicException)
            {
                return null;
            }
        }
    }
}
