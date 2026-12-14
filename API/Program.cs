using API.Exceptions;
using API.Security;
using API.Services;
using Application.DependencyInjection;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Inferastructure.DependencyInjection;
using Inferastructure.Services;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Threading.RateLimiting;
using API.Health;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Serilog;
using System.Text.Json;


// 1️⃣ إنشاء مُنشئ التطبيق (نقطة البداية)
var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 🛠️ مرحلة تسجيل الخدمات (Dependency Injection)
// ==========================================

// 📝 تفعيل Serilog للكتابة في Console + ملفات يومية داخل مجلد logs (احتفاظ 30 يوماً)
builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(
            path: "logs/pos-.log",
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 30,
            fileSizeLimitBytes: 50 * 1024 * 1024, // 50 MB لكل ملف
            rollOnFileSizeLimit: true,
            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}");
});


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

// تفعيل نظام تحديد عدد الطلبات (Rate Limiting) المتوافق مع تعدد الكاشيرات على نفس الشبكة المحلية
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // الحد لكل كاشير/مستخدم مصادق عليه (افتراضي 300 طلب/دقيقة لكل مستخدم مستقل!)
    int globalLimit = builder.Configuration.GetValue("RateLimiting:GlobalPermitLimit", 300);

    // الحد لمحاولات تسجيل الدخول لكل IP (افتراضي 15 محاولة/دقيقة لتجنب حظر الكاشيرات وقت بداية الوردية مع وجود Lockout بعد 5 محاولات لكل مستخدم)
    int loginLimit = builder.Configuration.GetValue("RateLimiting:LoginPermitLimit", 15);

    // ==========================================
    // 1. السياسة العامة: تقسيم حسب UserId للمصادقين (كل كاشير مستقل!) وحسب IP لغير المصادقين
    // ==========================================
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        string partitionKey;

        if (httpContext.User.Identity?.IsAuthenticated == true)
        {
            var userId = httpContext.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.User.FindFirst("userId")?.Value
                ?? httpContext.User.FindFirst("UserId")?.Value
                ?? httpContext.User.Identity.Name;

            partitionKey = !string.IsNullOrWhiteSpace(userId)
                ? $"user:{userId}"
                : $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
        }
        else
        {
            partitionKey = $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
        }

        return RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: partitionKey,
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = globalLimit,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 4
            });
    });

    // ==========================================
    // 2. سياسة تسجيل الدخول LoginPolicy
    // ==========================================
    options.AddPolicy("LoginPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"login:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = loginLimit,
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

// 🌐 إعداد سياسة CORS الصارمة (قراءة العناوين المسموحة من الإعدادات)
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("PosFrontendPolicy", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

// ❤️ تفعيل فحص حيوية السيرفر و SQL Server
builder.Services.AddHealthChecks()
    .AddCheck<SqlServerHealthCheck>("sqlserver");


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

// 1️⃣3️⃣ تفعيل صائد الأخطاء (يجب أن يكون في الأعلى ليمسك بأي خطأ يحدث تحته)
app.UseExceptionHandler();

// تسجيل طلبات HTTP باستخدام Serilog.
app.UseSerilogRequestLogging();

// 1️⃣4️⃣ تفعيل صفحات أكواد الحالة (ليقوم بتحويل أخطاء 404 أو 401 إلى JSON عبر ProblemDetails)
app.UseStatusCodePages();

app.UseCors("PosFrontendPolicy");

// ✅ المصادقة أولاً لكي يتعرّف الـ RateLimiter على هوية كل كاشير (UserId) بشكل مستقل

// 1️⃣5️⃣ تفعيل التحقق من الهوية (يفك التوكن ويسأل: مَن أنت؟)
app.UseAuthentication();

//  تفعيل Rate Limiting Middleware لتحديد عدد الطلبات المسموح بها خلال فترة زمنية معينة لكل مستخدم أو عنوان IP، بهدف حماية الـ API من كثرة الطلبات والضغط الزائد وهجمات حجب الخدمة (DoS).
app.UseRateLimiter();
// 1️⃣6️⃣ تفعيل الصلاحيات (يقرأ الصلاحيات ويسأل: هل مسموح لك بالدخول هنا؟)
app.UseAuthorization();

// 1️⃣7️⃣ ربط الروابط (Routes) بالكنترولرات لتنفيذ العمليات
app.MapControllers();


//  مسار Health Check متاح للمراقبة بدون توكن (ولا يكشف أي بيانات حساسة!)
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var payload = new
        {
            status = report.Status.ToString(),
            timestampUtc = DateTime.UtcNow,
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                durationMs = Math.Round(e.Value.Duration.TotalMilliseconds, 1)
            })
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
}).AllowAnonymous();

// 1️⃣8️⃣ تشغيل السيرفر! 🚀
app.Run();

public partial class Program { }