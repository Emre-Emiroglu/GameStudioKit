using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// SHA-256 hashes in the lowercase hex format written by <c>sha256sum</c>, so the C# installer and
    /// <c>Installer~/install-studio.sh</c> share the same install manifest.
    /// </summary>
    public static class FileHashUtility
    {
        #region Executes
        /// <summary>Hash of a file's bytes.</summary>
        public static string HashFile(string path)
        {
            using SHA256 sha = SHA256.Create();
            using FileStream stream = File.OpenRead(path);

            return ToHex(sha.ComputeHash(stream));
        }

        /// <summary>Hash of a text encoded as UTF-8 without BOM.</summary>
        public static string HashText(string text)
        {
            using SHA256 sha = SHA256.Create();

            return ToHex(sha.ComputeHash(new UTF8Encoding(false).GetBytes(text)));
        }
        #endregion

        #region Utilities
        private static string ToHex(byte[] bytes)
        {
            StringBuilder builder = new StringBuilder(bytes.Length * 2);

            foreach (byte value in bytes)
                builder.Append(value.ToString("x2"));

            return builder.ToString();
        }
        #endregion
    }
}
