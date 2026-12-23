
using System;
using System.Security.Cryptography;
using System.Text;

namespace BankingInsurance.Api.Infrastructure
{
    /// <summary>
    /// AES-CBC/PKCS7 encryption compatible with the existing
    /// ASP.NET WebForms AES implementation.
    ///
    /// Key and IV are interpreted as UTF-8 bytes, not hexadecimal bytes.
    /// </summary>
    public static class AesConfigurationCrypto
    {
        public static string Encrypt(
            string message,
            string ivForKey,
            string key)
        {
            ArgumentNullException.ThrowIfNull(message);

            byte[] iv = Encoding.UTF8.GetBytes(ivForKey);
            byte[] keyBytes = Encoding.UTF8.GetBytes(key);

            ValidateKeyAndIv(keyBytes, iv);

            using Aes aes = Aes.Create();

            aes.KeySize = 256;
            aes.BlockSize = 128;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = keyBytes;
            aes.IV = iv;

            using ICryptoTransform encryptor = aes.CreateEncryptor();

            byte[] plainBytes = Encoding.UTF8.GetBytes(message);

            byte[] encryptedBytes = encryptor.TransformFinalBlock(
                plainBytes,
                0,
                plainBytes.Length);

            return Convert.ToBase64String(encryptedBytes);
        }

        public static string Decrypt(
            string encryptedText,
            string ivForKey,
            string key)
        {
            if (string.IsNullOrWhiteSpace(encryptedText))
            {
                throw new ArgumentException(
                    "Encrypted text is required.",
                    nameof(encryptedText));
            }

            byte[] iv = Encoding.UTF8.GetBytes(ivForKey);
            byte[] keyBytes = Encoding.UTF8.GetBytes(key);

            ValidateKeyAndIv(keyBytes, iv);

            byte[] cipherBytes =
                Convert.FromBase64String(encryptedText);

            using Aes aes = Aes.Create();

            aes.KeySize = 256;
            aes.BlockSize = 128;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = keyBytes;
            aes.IV = iv;

            using ICryptoTransform decryptor = aes.CreateDecryptor();

            byte[] plainBytes = decryptor.TransformFinalBlock(
                cipherBytes,
                0,
                cipherBytes.Length);

            return Encoding.UTF8.GetString(plainBytes);
        }

        private static void ValidateKeyAndIv(
            byte[] keyBytes,
            byte[] iv)
        {
            if (keyBytes.Length != 32)
            {
                throw new CryptographicException(
                    "AES-256 requires a 32-byte key. " +
                    "Check the configured key encoding and length.");
            }

            if (iv.Length != 16)
            {
                throw new CryptographicException(
                    "AES-CBC requires a 16-byte IV. " +
                    "Check the configured IV encoding and length.");
            }
        }
    }
}
