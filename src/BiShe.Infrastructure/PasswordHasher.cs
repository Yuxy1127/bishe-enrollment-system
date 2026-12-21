using System.Security.Cryptography;

namespace BiShe.Infrastructure;

// 密码存储安全说明：
// 1. 明文或可逆加密：只要能解密还原原始密码，密钥泄露后就可能恢复所有密码，因此不能用于保存用户密码。
// 2. 哈希：单向计算，不能从结果还原密码；登录时用相同参数重新计算并比较结果。
// 3. 随机盐：每个密码生成独立的随机字节，使相同密码得到不同哈希，防止彩虹表和批量比对。
// 4. PBKDF2-SHA256：基于 HMAC-SHA256 的慢哈希，通过 120000 次迭代增加暴力破解成本。
// 5. 存储内容：保存算法标识、迭代次数、随机盐和派生密钥，不保存明文密码。
// 6. 验证方式：解析盐和参数，重新推导密钥，再用 FixedTimeEquals 做固定时间比较。
public static class PasswordHasher
{
    // 迭代次数越高，攻击者猜测密码所需的计算成本越高；本项目使用 120000 次。
    private const int Iterations = 120_000;
    // 每个密码独立生成 16 字节随机盐，即 128 位随机值。
    private const int SaltSize = 16;
    // PBKDF2 输出的派生密钥长度为 32 字节，即 256 位。
    private const int KeySize = 32;

    public static string Hash(string password)
    {
        // 每次调用都生成新的随机盐，因此即使两个用户密码相同，数据库中保存的哈希也不同。
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySize);
        // 存储格式：PBKDF2-SHA256$迭代次数$Base64盐$Base64派生密钥。
        return $"PBKDF2-SHA256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string encoded)
    {
        try
        {
            // 验证时从存储字符串读取算法、迭代次数和盐，再用相同输入重新推导，而不是解密原密码。
            var parts = encoded.Split('$');
            if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256")
            {
                return false;
            }

            var iterations = int.Parse(parts[1]);
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expected.Length);
            // 固定时间比较可避免普通逐字节比较的耗时差异泄露哈希信息。
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }
}
