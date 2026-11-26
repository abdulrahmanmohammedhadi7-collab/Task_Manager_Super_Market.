using API.Exceptions;
using API.Security;
using API.Services;
using Application.DependencyInjection;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Inferastructure.DependencyInjection;
using Inferastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.IdentityModel.Tokens.Jwt;
using System.Threading.RateLimiting;


// 1️⃣ إنشاء مُنشئ التطبيق (نقطة البداية)
var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 🛠️ مرحلة تسجيل الخدمات (Dependency Injection)
// ==========================================


// 2️⃣ تفعيل ميزة إرجاع الأخطاء بصيغة JSON قياسية (Problem Details)
builder.Services.AddProblemDetails();
// 3️⃣ تسجيل صائد الأخطاء العالمي الذي برمجناه لالتقاط (Exceptions) وتحويلها لـ JSON
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();


// 4️⃣ تفعيل القدرة على قراءة بيانات طلب الـ HTTP (مثل الـ Headers والـ Token)
builder.Services.AddHttpContextAccessor();
// 5️⃣ تسجيل الجاسوس الخاص بنا ليتم حقنه في الـ Handlers للحصول على هوية المستخدم (UserId)
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();


// 6️⃣ تفعيل ميزة الكنترولرات (الـ APIs)
builder.Services.AddControllers();
// 7️⃣ تفعيل ميزة توليد توثيق الـ API (Swagger / OpenAPI)
builder.Services.AddOpenApi();

// 🌟 8️⃣ [הتعديل السحري]: منع دوت نت من التلاعب بأسماء الجيوب (Claims) בתוך התوكن!
// هذا السطر يضمن أن جيب "Permission" יبقى باسمه ولا يُغيره دوت نت لرابط طويل.
JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();

// 8️⃣ استدعاء وتسجيل كل خدمات طبقة البنية التحتية (الداتابيز، الـ Repositories، التشفير)
builder.Services.AddInfrastructure(builder.Configuration);
// 9️⃣ استدعاء وتسجيل כל خدمات طبقة العقل المدبر (MediatR, FluentValidation, Behaviors)
builder.Services.AddApplication();

// 🌟 تسجيل وتجهيز سياسات الحماية من الضغط
builder.Services.AddRateLimiter(options =>
{
    // ماذا نفعل للشخص تجاوز الحد؟ נرجع كود 429 (Too Many Requests)
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // 1. السياسة العامة (لكل الـ API): 100 طلب كل دقيقة لكل مستخدم (IP)
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 100, // 100 طلب كحد أقصى
                Window = TimeSpan.FromMinutes(1) // كل 1 دقيقة
            }));

    // 2. السياسة الصارمة (لـ Login فقط): 5 محاولات فقط כל دقيقة
    options.AddPolicy("LoginPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 5, // 5 محاولات فقط (يمنع التخمين العنيف Brute-Force)
                Window = TimeSpan.FromMinutes(1)
            }));
});


// 🔟 إعدادات الأمان والصلاحيات (Authorization)
builder.Services.AddAuthorization(options =>
{
    // أ) نجبر النظام أن أي مسار (Endpoint) يجب أن يتطلب مستخدماً مسجل الدخول كإجراء افتراضي
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
// ب) تسجيل "المترجم الديناميكي" ليقرأ أي صلاحية نكتبها في الـ Controller
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
// ج) تسجيل "حارس البوابة" الذي يفحص التوكن ليتأكد من امتلاك المستخدم للصلاحية المطلوبة
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

// لتوفير الوقت الحالي بتوقيت UTC والتوقيت المحلي لليمن (UTC+3).
builder.Services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

// ==========================================
// 🚀 مرحلة بناء التطبيق وتفعيل الـ Middlewares
// ==========================================
var app = builder.Build();

// 1️⃣1️⃣ تشغيل توثيق الـ API (Swagger) فقط في بيئة التطوير (Development) لغرض الفحص
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// 1️⃣2️⃣ إجبار جميع الطلبات على استخدام اتصال آمن (HTTPS)
app.UseHttpsRedirection();

// يحد من عدد الطلبات المسموح بها لكل عميل وفق السياسات المحددة.
app.UseRateLimiter();

// 1️⃣3️⃣ تفعيل صائد الأخطاء (يجب أن يكون في الأعلى ليمسك بأي خطأ يحدث تحته)
app.UseExceptionHandler();
// 1️⃣4️⃣ تفعيل صفحات أكواد الحالة (ليقوم بتحويل أخطاء 404 أو 401 إلى JSON عبر ProblemDetails)
app.UseStatusCodePages();


// 1️⃣5️⃣ تفعيل التحقق من الهوية (يفك التوكن ويسأل: مَن أنت؟)
app.UseAuthentication();
// 1️⃣6️⃣ تفعيل الصلاحيات (يقرأ الصلاحيات ويسأل: هل مسموح لك بالدخول هنا؟)
app.UseAuthorization();


// 1️⃣7️⃣ ربط الروابط (Routes) بالكنترولرات لتنفيذ العمليات
app.MapControllers();

// 1️⃣8️⃣ تشغيل السيرفر! 🚀
app.Run();