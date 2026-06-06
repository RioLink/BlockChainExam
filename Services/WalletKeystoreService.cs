using BlockChainExam.Models;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BlockChainExam.Services
{
    public class WalletKeystoreService
    {
        private const int CurrentVersion = 1;
        private const int SaltSize = 16;
        private const int KeySize = 32;
        private const int MacKeySize = 32;
        private const int DerivationIterations = 210_000;

        private readonly string _storageDirectory;
        private readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true
        };

        public WalletKeystoreService(string? storageDirectory = null)
        {
            _storageDirectory = storageDirectory ?? AppContext.BaseDirectory;
            Directory.CreateDirectory(_storageDirectory);
        }

        public bool WalletExists(string name)
        {
            return File.Exists(GetWalletFilePath(name));
        }

        public List<string> GetWalletNames()
        {
            return Directory
                .EnumerateFiles(_storageDirectory, "wallet_*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(fileName => fileName != null)
                .Select(fileName => fileName!["wallet_".Length..])
                .OrderBy(name => name)
                .ToList();
        }

        public void SaveWallet(Wallet wallet, string password)
        {
            ArgumentNullException.ThrowIfNull(wallet);
            ValidatePassword(password);

            var filePath = GetWalletFilePath(wallet.Name);
            var salt = RandomNumberGenerator.GetBytes(SaltSize);

            var derivedKey = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                DerivationIterations,
                HashAlgorithmName.SHA256,
                KeySize + MacKeySize);

            var encryptionKey = derivedKey[..KeySize];
            var macKey = derivedKey[KeySize..];

            using var aes = Aes.Create();
            aes.KeySize = KeySize * 8;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = encryptionKey;
            aes.GenerateIV();

            byte[] encryptedPrivateKey;
            using (var encryptor = aes.CreateEncryptor())
            {
                var privateKey = wallet.ExportPrivateKey();
                encryptedPrivateKey = encryptor.TransformFinalBlock(privateKey, 0, privateKey.Length);
                CryptographicOperations.ZeroMemory(privateKey);
            }

            var authenticationData = BuildAuthenticationData(
                CurrentVersion,
                DerivationIterations,
                wallet.Name,
                wallet.Address,
                wallet.PublicKey,
                salt,
                aes.IV,
                encryptedPrivateKey);

            byte[] authenticationTag;
            using (var hmac = new HMACSHA256(macKey))
            {
                authenticationTag = hmac.ComputeHash(authenticationData);
            }

            var keystore = new WalletKeystoreData
            {
                Version = CurrentVersion,
                Name = wallet.Name,
                Address = wallet.Address,
                PublicKey = Convert.ToBase64String(wallet.PublicKey),
                EncryptedPrivateKey = Convert.ToBase64String(encryptedPrivateKey),
                Salt = Convert.ToBase64String(salt),
                IV = Convert.ToBase64String(aes.IV),
                AuthenticationTag = Convert.ToBase64String(authenticationTag),
                DerivationIterations = DerivationIterations
            };

            var json = JsonSerializer.Serialize(keystore, _jsonOptions);
            var temporaryPath = filePath + ".tmp";

            try
            {
                File.WriteAllText(temporaryPath, json);
                File.Move(temporaryPath, filePath, true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }

                CryptographicOperations.ZeroMemory(derivedKey);
                CryptographicOperations.ZeroMemory(encryptionKey);
                CryptographicOperations.ZeroMemory(macKey);
            }
        }

        public Wallet LoadWallet(string name, string password)
        {
            ValidatePassword(password);

            var filePath = GetWalletFilePath(name);
            var json = File.ReadAllText(filePath);
            var keystore = JsonSerializer.Deserialize<WalletKeystoreData>(json)
                ?? throw new InvalidDataException("Файл гаманця пошкоджено.");

            ValidateKeystore(keystore, name);

            byte[] publicKey;
            byte[] encryptedPrivateKey;
            byte[] salt;
            byte[] iv;
            byte[] authenticationTag;

            try
            {
                publicKey = Convert.FromBase64String(keystore.PublicKey);
                encryptedPrivateKey = Convert.FromBase64String(keystore.EncryptedPrivateKey);
                salt = Convert.FromBase64String(keystore.Salt);
                iv = Convert.FromBase64String(keystore.IV);
                authenticationTag = Convert.FromBase64String(keystore.AuthenticationTag);
            }
            catch (FormatException ex)
            {
                throw new InvalidDataException("Файл гаманця пошкоджено.", ex);
            }

            var derivedKey = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                keystore.DerivationIterations,
                HashAlgorithmName.SHA256,
                KeySize + MacKeySize);

            var encryptionKey = derivedKey[..KeySize];
            var macKey = derivedKey[KeySize..];

            try
            {
                var authenticationData = BuildAuthenticationData(
                    keystore.Version,
                    keystore.DerivationIterations,
                    keystore.Name,
                    keystore.Address,
                    publicKey,
                    salt,
                    iv,
                    encryptedPrivateKey);

                byte[] calculatedTag;
                using (var hmac = new HMACSHA256(macKey))
                {
                    calculatedTag = hmac.ComputeHash(authenticationData);
                }

                if (!CryptographicOperations.FixedTimeEquals(authenticationTag, calculatedTag))
                {
                    throw new Exception("Невірний пароль");
                }

                byte[] privateKey;
                try
                {
                    using var aes = Aes.Create();
                    aes.KeySize = KeySize * 8;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = encryptionKey;
                    aes.IV = iv;

                    using var decryptor = aes.CreateDecryptor();
                    privateKey = decryptor.TransformFinalBlock(
                        encryptedPrivateKey,
                        0,
                        encryptedPrivateKey.Length);
                }
                catch (CryptographicException ex)
                {
                    throw new Exception("Невірний пароль", ex);
                }

                ValidateKeyPair(publicKey, privateKey);
                return new Wallet(keystore.Name, keystore.Address, publicKey, privateKey);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(derivedKey);
                CryptographicOperations.ZeroMemory(encryptionKey);
                CryptographicOperations.ZeroMemory(macKey);
            }
        }

        private string GetWalletFilePath(string name)
        {
            if (string.IsNullOrWhiteSpace(name) ||
                name is "." or ".." ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new ArgumentException("Некоректне ім'я гаманця.", nameof(name));
            }

            return Path.Combine(_storageDirectory, $"wallet_{name}.json");
        }

        private static void ValidatePassword(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new ArgumentException("Пароль не може бути порожнім.", nameof(password));
            }
        }

        private static void ValidateKeystore(WalletKeystoreData keystore, string expectedName)
        {
            if (keystore.Version != CurrentVersion ||
                keystore.Name != expectedName ||
                string.IsNullOrWhiteSpace(keystore.Address) ||
                string.IsNullOrWhiteSpace(keystore.PublicKey) ||
                string.IsNullOrWhiteSpace(keystore.EncryptedPrivateKey) ||
                string.IsNullOrWhiteSpace(keystore.Salt) ||
                string.IsNullOrWhiteSpace(keystore.IV) ||
                string.IsNullOrWhiteSpace(keystore.AuthenticationTag) ||
                keystore.DerivationIterations < 10_000 ||
                keystore.DerivationIterations > 2_000_000)
            {
                throw new InvalidDataException("Файл гаманця пошкоджено.");
            }
        }

        private static void ValidateKeyPair(byte[] publicKey, byte[] privateKey)
        {
            try
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportECPrivateKey(privateKey, out _);
                var restoredPublicKey = ecdsa.ExportSubjectPublicKeyInfo();

                if (!CryptographicOperations.FixedTimeEquals(publicKey, restoredPublicKey))
                {
                    throw new InvalidDataException("Ключі у файлі гаманця не відповідають один одному.");
                }
            }
            catch (CryptographicException ex)
            {
                throw new InvalidDataException("Приватний ключ у файлі гаманця пошкоджено.", ex);
            }
        }

        private static byte[] BuildAuthenticationData(
            int version,
            int derivationIterations,
            string name,
            string address,
            byte[] publicKey,
            byte[] salt,
            byte[] iv,
            byte[] encryptedPrivateKey)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8, true);

            writer.Write(version);
            writer.Write(derivationIterations);
            writer.Write(name);
            writer.Write(address);
            writer.Write(publicKey.Length);
            writer.Write(publicKey);
            writer.Write(salt.Length);
            writer.Write(salt);
            writer.Write(iv.Length);
            writer.Write(iv);
            writer.Write(encryptedPrivateKey.Length);
            writer.Write(encryptedPrivateKey);
            writer.Flush();

            return stream.ToArray();
        }

        private sealed class WalletKeystoreData
        {
            public int Version { get; set; }
            public string Name { get; set; } = string.Empty;
            public string Address { get; set; } = string.Empty;
            public string PublicKey { get; set; } = string.Empty;
            public string EncryptedPrivateKey { get; set; } = string.Empty;
            public string Salt { get; set; } = string.Empty;
            public string IV { get; set; } = string.Empty;
            public string AuthenticationTag { get; set; } = string.Empty;
            public int DerivationIterations { get; set; }
        }
    }
}
