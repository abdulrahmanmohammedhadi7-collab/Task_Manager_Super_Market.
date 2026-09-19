using Application.Interfaces;
using Application.Interfaces.Repositories;
using Application.Interfaces.Security;
using Inferastructure.Data;
using Inferastructure.Repositories;
using Inferastructure.Services;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens; 
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Inferastructure.DependencyInjection
{

    public static class InfrastructureDI
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            // 🟢 DbContext Registration
            services.AddDbContextPool<AppDbContext>(options =>
                options.UseSqlServer(
                    configuration.GetConnectionString("DefaultConnection")));

            // ========================================================
            // 🛡️ إعدادات حماية وقراءة التوكن (JWT Authentication)
            // ========================================================

            var secretKey = configuration["Jwt:Secret"];// جلب المفتاح السري لفك التشفير من ملف الإعدادات


            services.AddAuthentication(options =>
            {
                // نخبر النظام أننا نعتمد على JWT وليس Cookies
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,           // هل السيرفر الذي أصدر التوكن موثوق؟ (تفعيل الفحص)
                    ValidateAudience = true,         // هل التوكن مخصص لهذا النظام؟ (تفعيل الفحص)
                    ValidateLifetime = true,         // 🌟 האם انتهى זמן التوكن؟ (אهم פحص لرفض التوكن المنتهي آلياً)
                    ValidateIssuerSigningKey = true, // هل الختم (التوقيع) صحيح ولم يتم تزويره؟ (تفعيل الفحص)

                    ValidIssuer = configuration["Jwt:Issuer"],     // تحديد اسم سيرفرنا الموثوق للمطابقة
                    ValidAudience = configuration["Jwt:Audience"], // تحديد اسم النظام المستهدف للمطابقة

                    // تحويل المفتاح السري إلى صيغة مشفرة لمطابقته مع ختم التوكن القادم من الموبايل
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey!)),

                    ClockSkew = TimeSpan.Zero // إلغاء فترة السماح (5 دقائق الافتراضية) لكي ينتهي التوكن في نفس الثانية המحددة
                };
            });



            // ربط الـ Interfaces بتنفيذاتها الفعلية.
            // عند طلب Interface داخل أي Handler أو Service، يستخدم الـ DI هذه التسجيلات
            services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
            services.AddScoped<ICategoryRepository, CategoryRepository>();
            services.AddScoped<IPasswordHasher, PasswordHasherService>();
            services.AddScoped<IJwtProvider, JwtProvider>();
            services.AddScoped<IRolePermissionRepository, RolePermissionRepository>();
            services.AddScoped<IProductRepository, ProductRepository>();
            services.AddScoped<ITaxClassRepository, TaxClassRepository>();
            services.AddScoped<ISupplierRepository, SupplierRepository>();
            services.AddScoped<ICustomerRepository, CustomerRepository>();
            services.AddScoped<IExchangeRateRepository, ExchangeRateRepository>();
            services.AddScoped<IPermissionGroupRepository, PermissionGroupRepository>();
            services.AddScoped<IOpeningBalanceRepository, OpeningBalanceRepository>();
           
            return services;
        }
    }
}
