
using System;
using System.Security.Cryptography;
using System.Text;

namespace BankingInsurance.Api;

public sealed class LegacyPasswordVerifier
{
    public bool Verify(
        string enteredPassword,
        string saltFromDatabase,
        string storedHashFromDatabase)
    {
        if (string.IsNullOrEmpty(enteredPassword) ||
            string.IsNullOrEmpty(saltFromDatabase) ||
            string.IsNullOrEmpty(storedHashFromDatabase))
        {
            return false;
        }

        // Legacy code: _password = _saltValue + _password;
        string combinedPassword = saltFromDatabase + enteredPassword;

        // UnicodeEncoding uses UTF-16 little-endian, matching
        // the original Web Forms UnicodeEncoding implementation.
        byte[] inputBytes = Encoding.Unicode.GetBytes(combinedPassword);

        byte[] hashBytes = SHA256.HashData(inputBytes);
        string calculatedHash = Convert.ToBase64String(hashBytes);

        byte[] calculatedBytes = Encoding.ASCII.GetBytes(calculatedHash);
        byte[] storedBytes = Encoding.ASCII.GetBytes(storedHashFromDatabase);

        return calculatedBytes.Length == storedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(
                   calculatedBytes,
                   storedBytes);
    }

    // Equivalent to the legacy EncryptUsingSHA2Algorithm method.
    public static string EncryptUsingSHA2Algorithm(string password)
    {
        byte[] bytes = Encoding.Unicode.GetBytes(password);
        byte[] hash = SHA256.HashData(bytes);

        return Convert.ToBase64String(hash);
    }
}
