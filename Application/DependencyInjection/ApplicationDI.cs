using Application.Behaviors;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Application.DependencyInjection
{
    public static class ApplicationDI
    {
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            //1. جلب ملفات المشروع الحالي (Application)
            var assembly = Assembly.GetExecutingAssembly();

            // 2. تفعيل مكتبة MediatR (ساعي البريد)
            services.AddMediatR(cfg =>
            {
                // أ) ابحث في هذا المشروع عن أي كلاس يورث IRequestHandler (الـ Handlers) وسجله تلقائياً.
                cfg.RegisterServicesFromAssembly(assembly);

                // أضف نقطة تفتيش (ValidationBehavior) لفحص الطلبات والتحقق منها
                // قبل تنفيذ الـ Handler.
                cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

            });

            // 3. تفعيل مكتبة FluentValidation (المُفتشين)
            // ابحث في هذا المشروع عن أي كلاس يورث AbstractValidator وسجله تلقائياً.
            services.AddValidatorsFromAssembly(assembly);

           

            return services;
        }
    }
}