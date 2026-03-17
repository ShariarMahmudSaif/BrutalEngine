using System.Security.Cryptography;

namespace BrutalEngine.Core.Security;

/// <summary>
/// AES-256-GCM encryption for securing metadata exports and sensitive data.
/// Used for encrypted database backups and secure evidence packaging.
/// </summary>
public static class AesEncryption
{
    private const int KeySize = 32; // 256 bits
    private const int NonceSize = 12; // 96 bits for GCM
    private const int TagSize = 16; // 128-bit auth tag

    /// <summary>
    /// Derives an AES-256 key from a password using PBKDF2.
    /// </summary>
    public static byte[] DeriveKey(string password, byte[] salt, int iterations = 100_000)
    {
        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256);
        return pbkdf2.GetBytes(KeySize);
    }

    /// <summary>
    /// Encrypts data using AES-256-GCM. Returns nonce + ciphertext + tag.
    /// </summary>
    public static byte[] Encrypt(byte[] plaintext, byte[] key)
    {
        if (key.Length != KeySize)
            throw new ArgumentException($"Key must be {KeySize} bytes.");

        var nonce = new byte[NonceSize];
        RandomNumberGenerator.Fill(nonce);

        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        // Layout: [nonce][ciphertext][tag]
        var result = new byte[NonceSize + ciphertext.Length + TagSize];
        Buffer.BlockCopy(nonce, 0, result, 0, NonceSize);
        Buffer.BlockCopy(ciphertext, 0, result, NonceSize, ciphertext.Length);
        Buffer.BlockCopy(tag, 0, result, NonceSize + ciphertext.Length, TagSize);

        return result;
    }

    /// <summary>
    /// Decrypts data encrypted with Encrypt().
    /// </summary>
    public static byte[] Decrypt(byte[] encryptedData, byte[] key)
    {
        if (key.Length != KeySize)
            throw new ArgumentException($"Key must be {KeySize} bytes.");
        if (encryptedData.Length < NonceSize + TagSize)
            throw new ArgumentException("Invalid encrypted data.");

        var nonce = new byte[NonceSize];
        Buffer.BlockCopy(encryptedData, 0, nonce, 0, NonceSize);

        int ciphertextLength = encryptedData.Length - NonceSize - TagSize;
        var ciphertext = new byte[ciphertextLength];
        Buffer.BlockCopy(encryptedData, NonceSize, ciphertext, 0, ciphertextLength);

        var tag = new byte[TagSize];
        Buffer.BlockCopy(encryptedData, NonceSize + ciphertextLength, tag, 0, TagSize);

        var plaintext = new byte[ciphertextLength];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);

        return plaintext;
    }

    /// <summary>
    /// Encrypts a file and writes the result to the output path.
    /// </summary>
    public static void EncryptFile(string inputPath, string outputPath, byte[] key)
    {
        var plaintext = File.ReadAllBytes(inputPath);
        var encrypted = Encrypt(plaintext, key);
        File.WriteAllBytes(outputPath, encrypted);
    }

    /// <summary>
    /// Decrypts a file and writes the result to the output path.
    /// </summary>
    public static void DecryptFile(string inputPath, string outputPath, byte[] key)
    {
        var encrypted = File.ReadAllBytes(inputPath);
        var decrypted = Decrypt(encrypted, key);
        File.WriteAllBytes(outputPath, decrypted);
    }

    public static byte[] GenerateSalt(int size = 16)
    {
        var salt = new byte[size];
        RandomNumberGenerator.Fill(salt);
        return salt;
    }
}
