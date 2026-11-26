using Application.Interfaces.Services;
using Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Infrastructure.Services
{
    public class JwtProvider : IJwtProvider
    {
        private readonly IConfiguration _configuration;
        public JwtProvider(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        // الدالة المسؤولة عن إنشاء JWT للمستخدم
        public string GenerateToken(User user, List<string> Permissions)
        {
            // قراءة المفتاح السري من ملف الإعدادات
            var secretKey = _configuration["Jwt:Secret"];

            // تحويل المفتاح السري إلى مفتاح تشفير يمكن استخدامه في توقيع التوكن
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey!));

            // إنشاء بيانات التوقيع باستخدام خوارزمية HmacSha256
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            // إنشاء قائمة الـ Claims التي سيتم تخزينها داخل الـ JWT
            var claims = new List<Claim>
            {
                // تخزين رقم المستخدم
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),

                // تخزين اسم المستخدم
                new Claim(ClaimTypes.Name, user.Username),

                // إنشاء معرف فريد لهذا التوكن (JWT ID)
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            // المرور على جميع صلاحيات المستخدم
            foreach (var permission in Permissions)
            {
                // إضافة كل صلاحية كـ Claim مستقل داخل التوكن
                claims.Add(new Claim("Permission", permission));
            }

            // قراءة عدد ساعات صلاحية التوكن من ملف الإعدادات
            var expireHours = Convert.ToDouble(_configuration["Jwt:ExpireHours"]);

            // إنشاء كائن الـ JWT
            var token = new JwtSecurityToken(

                // من أصدر هذا التوكن
                issuer: _configuration["Jwt:Issuer"],

                // لمن هذا التوكن مسموح أن يُستخدم
                audience: _configuration["Jwt:Audience"],

                // جميع البيانات المخزنة داخل التوكن
                claims: claims,

                // وقت انتهاء صلاحية التوكن
                expires: DateTime.UtcNow.AddHours(expireHours),

                // توقيع التوكن بالمفتاح السري
                signingCredentials: credentials
            );

            // تحويل كائن JWT إلى نص (String) وإرجاعه للعميل
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}