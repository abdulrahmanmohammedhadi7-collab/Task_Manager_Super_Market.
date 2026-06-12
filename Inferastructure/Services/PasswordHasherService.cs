using Application.Interfaces.Security;
using BCrypt.Net;

namespace Inferastructure.Services;

public class PasswordHasherService : IPasswordHasher
{
    public string HashPassword(string password)
    {
        // تشفير قوي جداً لا يمكن عكسه
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    public bool VerifyPassword(string password, string hashedPassword)
    {
      //  string cleanHash = hashedPassword.Trim();

      //  if (string.IsNullOrEmpty(cleanHash)) return false;

        // يقارن الكلمة المدخلة بالتشفير المحفوظ في الداتابيز
        return BCrypt.Net.BCrypt.Verify(password, hashedPassword);
    }
}