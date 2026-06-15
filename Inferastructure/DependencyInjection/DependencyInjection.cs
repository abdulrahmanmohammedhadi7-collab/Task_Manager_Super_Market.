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


            // 🌟 الكود الذي سيعلم السيرفر كيف يفهم التوكن (JWT)
            var secretKey = configuration["Jwt:Secret"]; // نفس المفتاح الذي صنعنا به التوكن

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
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true, // 🌟 أهم شرط: يرفض التوكن إذا انتهى وقته!
                    ValidateIssuerSigningKey = true, // يتأكد أن التوكن لم يتم تزويره من هاكر

                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidAudience = configuration["Jwt:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey!)),

                    // منع إضافة 5 دقائق إضافية لوقت الانتهاء (اختياري)
                    ClockSkew = TimeSpan.Zero
                };
            });



            // 🟢 2. Generic Repository Registration (المستودع الشامل)
            services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
            services.AddScoped<ICategoryRepository, CategoryRepository>();
            services.AddScoped<IPasswordHasher, PasswordHasherService>();
            services.AddScoped<IJwtProvider, JwtProvider>();
            services.AddScoped<IRoleRepository, RoleRepository>();
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IUserRoleRepository, UserRoleRepository>();
            services.AddScoped<IPermissionGroupRepository, PermissionGroupRepository>();
            services.AddScoped<IPermissionRepository, PermissionRepository>();
            services.AddScoped<IRolePermissionRepository, RolePermissionRepository>();
            services.AddScoped<IProductRepository, ProductRepository>();
            services.AddScoped<IInventoryBalanceRepository, InventoryBalanceRepository>();
            services.AddScoped<ITaxClassRepository, TaxClassRepository>();
            services.AddScoped<ISupplierRepository, SupplierRepository>();
            services.AddScoped<IProductUnitRepository, ProductUnitRepository>();
            services.AddScoped<ICustomerRepository, CustomerRepository>();
            services.AddScoped<IPeriodRepository, PeriodRepository>();
            services.AddScoped<ICurrencyRepository, CurrencyRepository>();
            services.AddScoped<IExchangeRateRepository, ExchangeRateRepository>();

            return services;
        }
    }
}
