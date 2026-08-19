
namespace Application.Interfaces.Security
{
     public interface IPasswordHasher
    {
        // تشفير كلمة المرور (عند إنشاء المستخدم)
        string HashPassword(string password);

        // التحقق من صحة كلمة المرور (عند تسجيل الدخول)
        bool VerifyPassword(string password, string hashedPassword);
    }
}
