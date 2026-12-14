using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ScrewGuard
{
    /// <summary>
    /// Stores the parameter-change password as a salted PBKDF2 hash in AppSet\ParamGuard.cfg.
    /// No default password: if the file is missing, guarded actions are blocked until a
    /// password is set from the Develop form.
    /// </summary>
    internal static class PasswordStore
    {
        private const int Iterations = 20000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        // Wrong-attempt lockout (shared by prompt and change dialog)
        private const int MaxFails = 5;
        private static readonly TimeSpan LockTime = TimeSpan.FromSeconds(60);
        private static int _fails;
        private static DateTime _lockedUntil = DateTime.MinValue;

        public static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AppSet", "ParamGuard.cfg"); }
        }

        public static bool IsSet
        {
            get { return Read() != null; }
        }

        public static int LockSecondsLeft
        {
            get
            {
                double s = (_lockedUntil - DateTime.Now).TotalSeconds;
                return s > 0 ? (int)Math.Ceiling(s) : 0;
            }
        }

        /// <summary>Checks a password. Counts failures and applies the lockout.</summary>
        public static bool Verify(string password)
        {
            if (LockSecondsLeft > 0) return false;
            string[] p = Read();
            if (p == null) return false;
            bool ok;
            try
            {
                byte[] salt = Convert.FromBase64String(p[2]);
                byte[] expected = Convert.FromBase64String(p[3]);
                int iter = int.Parse(p[1]);
                byte[] actual = Derive(password ?? "", salt, iter, expected.Length);
                ok = FixedEquals(actual, expected);
            }
            catch
            {
                ok = false;
            }
            if (ok)
            {
                _fails = 0;
            }
            else
            {
                _fails++;
                if (_fails >= MaxFails)
                {
                    _fails = 0;
                    _lockedUntil = DateTime.Now + LockTime;
                }
            }
            return ok;
        }

        public static void Save(string newPassword)
        {
            byte[] salt = new byte[SaltSize];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            byte[] hash = Derive(newPassword, salt, Iterations, HashSize);
            string line = "v1;" + Iterations + ";" + Convert.ToBase64String(salt) + ";" + Convert.ToBase64String(hash);
            string dir = Path.GetDirectoryName(FilePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, line, Encoding.ASCII);
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
        }

        private static string[] Read()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                string[] p = File.ReadAllText(FilePath, Encoding.ASCII).Trim().Split(';');
                if (p.Length != 4 || p[0] != "v1") return null;
                return p;
            }
            catch
            {
                return null;
            }
        }

        private static byte[] Derive(string password, byte[] salt, int iterations, int size)
        {
            using (var kdf = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password), salt, iterations))
            {
                return kdf.GetBytes(size);
            }
        }

        private static bool FixedEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
