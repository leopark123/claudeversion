using System;
using System.Security.Cryptography;
using System.Text;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// 密码加密工具
    /// </summary>
    public static class PasswordHasher
    {
        /// <summary>
        /// 使用 SHA256 加盐哈希密码
        /// </summary>
        /// <param name="password">明文密码</param>
        /// <param name="salt">盐值（可选，如果为空则自动生成）</param>
        /// <returns>哈希后的密码</returns>
        public static string HashPassword(string password, string salt = null)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("密码不能为空", nameof(password));

            // 如果没有提供盐值，生成一个
            if (string.IsNullOrEmpty(salt))
            {
                salt = GenerateSalt();
            }

            // 组合密码和盐值
            string saltedPassword = password + salt;

            // 使用 SHA256 进行哈希
            using (var sha256 = SHA256.Create())
            {
                byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(saltedPassword));
                StringBuilder builder = new StringBuilder();
                foreach (byte b in bytes)
                {
                    builder.Append(b.ToString("x2"));
                }

                // 返回格式：salt$hash
                return $"{salt}${builder}";
            }
        }

        /// <summary>
        /// 验证密码
        /// </summary>
        /// <param name="password">明文密码</param>
        /// <param name="hashedPassword">数据库中存储的哈希密码</param>
        /// <returns>是否匹配</returns>
        public static bool VerifyPassword(string password, string hashedPassword)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hashedPassword))
                return false;

            try
            {
                // 解析存储的哈希密码
                var parts = hashedPassword.Split('$');
                if (parts.Length != 2)
                {
                    // 旧版本没有盐值，直接哈希比对（兼容性）
                    return HashPasswordLegacy(password) == hashedPassword;
                }

                string salt = parts[0];
                string storedHash = parts[1];

                // 使用相同的盐值重新哈希输入的密码
                string newHash = HashPassword(password, salt);
                var newParts = newHash.Split('$');

                // 比对哈希值
                return newParts[1] == storedHash;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 生成随机盐值
        /// </summary>
        private static string GenerateSalt()
        {
            byte[] saltBytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(saltBytes);
            }
            return Convert.ToBase64String(saltBytes);
        }

        /// <summary>
        /// 旧版本密码哈希（无盐值，仅用于兼容）
        /// </summary>
        [Obsolete("此方法仅用于兼容旧数据，新密码请使用 HashPassword")]
        private static string HashPasswordLegacy(string password)
        {
            using (var sha256 = SHA256.Create())
            {
                byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
                StringBuilder builder = new StringBuilder();
                foreach (byte b in bytes)
                {
                    builder.Append(b.ToString("x2"));
                }
                return builder.ToString();
            }
        }

        /// <summary>
        /// 生成记住登录令牌
        /// </summary>
        public static string GenerateRememberToken()
        {
            byte[] tokenBytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(tokenBytes);
            }
            return Convert.ToBase64String(tokenBytes);
        }

        /// <summary>
        /// 验证密码强度
        /// </summary>
        /// <param name="password">密码</param>
        /// <returns>强度描述</returns>
        public static (bool IsValid, string Message) ValidatePasswordStrength(string password)
        {
            if (string.IsNullOrEmpty(password))
                return (false, "密码不能为空");

            if (password.Length < 6)
                return (false, "密码长度至少为 6 位");

            if (password.Length > 50)
                return (false, "密码长度不能超过 50 位");

            // 检查是否包含数字
            bool hasDigit = false;
            bool hasLetter = false;

            foreach (char c in password)
            {
                if (char.IsDigit(c)) hasDigit = true;
                if (char.IsLetter(c)) hasLetter = true;
            }

            if (!hasDigit || !hasLetter)
                return (false, "密码必须包含字母和数字");

            return (true, "密码强度符合要求");
        }
    }
}