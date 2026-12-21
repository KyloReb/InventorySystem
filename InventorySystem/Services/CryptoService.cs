using System;
using System.Security.Cryptography;

namespace InventorySystem.Services
{
    internal static class CryptoService
    {
        public static void CreateHash(string value, out string hash, out string salt)
        {
            byte[] saltBytes = RandomNumberGenerator.GetBytes(16);
            using (var derive = new Rfc2898DeriveBytes(value, saltBytes, 100000, HashAlgorithmName.SHA256))
            {
                hash = Convert.ToBase64String(derive.GetBytes(32));
                salt = Convert.ToBase64String(saltBytes);
            }
        }

        public static bool Verify(string value, string hash, string salt)
        {
            if (string.IsNullOrWhiteSpace(hash) || string.IsNullOrWhiteSpace(salt))
            {
                return false;
            }

            try
            {
                byte[] saltBytes = Convert.FromBase64String(salt);
                using (var derive = new Rfc2898DeriveBytes(value, saltBytes, 100000, HashAlgorithmName.SHA256))
                {
                    byte[] candidate = derive.GetBytes(32);
                    return CryptographicOperations.FixedTimeEquals(candidate, Convert.FromBase64String(hash));
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
