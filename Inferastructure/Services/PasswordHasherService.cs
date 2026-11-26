using Application.Interfaces.Services;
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
        // يقارن الكلمة المدخلة بالتشفير المحفوظ في الداتابيز
        return BCrypt.Net.BCrypt.Verify(password, hashedPassword);
    }
}