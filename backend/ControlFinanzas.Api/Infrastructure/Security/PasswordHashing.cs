using System.Text;

namespace ControlFinanzas.Api.Infrastructure.Security;

public static class PasswordHashing
{
    public const int WorkFactor = 12;

    public static string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (Encoding.UTF8.GetByteCount(password) > 72)
        {
            throw new ArgumentException("Password must not exceed 72 UTF-8 bytes.", nameof(password));
        }

        return BCrypt.Net.BCrypt.HashPassword(password, workFactor: WorkFactor);
    }

    public static bool Verify(string password, string passwordHash) =>
        BCrypt.Net.BCrypt.Verify(password, passwordHash);
}
