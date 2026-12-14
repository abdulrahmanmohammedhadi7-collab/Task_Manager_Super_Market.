using Application.Interfaces.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Api.IntegrationTests.Simulation3M.Infrastructure;

public sealed class SimulationWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string ExpectedTestDatabaseName = "SuperMarketDB_Tests";
    public const string SimPrefix = "SIM3M_";

    public const string SimulationConnectionString =
        "Server=.;Database=SuperMarketDB_Tests;Trusted_Connection=True;TrustServerCertificate=True;Max Pool Size=200;";

    public SimulatedDateTimeProvider Clock { get; } = new(new DateTime(2027, 1, 1, 8, 0, 0));
    public SimulationWebApplicationFactory()
    {
        EnforceTestDatabaseOnlyGuard(SimulationConnectionString);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        EnforceTestDatabaseOnlyGuard(SimulationConnectionString);

        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", SimulationConnectionString);
        builder.UseSetting("RateLimiting:GlobalPermitLimit", "100000");
        builder.UseSetting("RateLimiting:LoginPermitLimit", "10000");

        builder.ConfigureServices(services =>
        {
            // استبدال IDateTimeProvider بالساعة الوهمية القابلة للتحكم عبر 3 أشهر
            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(Clock);
        });
    }

    /// <summary>
    /// حارس أمان حديدي: يمنع منعاً باتاً أي اتصال بقاعدة البيانات الإنتاجية SuperMarketDB!
    /// </summary>
    public static void EnforceTestDatabaseOnlyGuard(string connectionString)
    {
        var csb = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(csb.InitialCatalog, ExpectedTestDatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"🚨 خطأ أمان حرج: ممنوع تشغيل المحاكاة على قاعدة البيانات '{csb.InitialCatalog}'! يُسمح فقط بـ '{ExpectedTestDatabaseName}'.");
        }
    }

    public void ClearAllCaches()
    {
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetService<IExchangeRateCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<ITaxCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<ICategoryCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<ISettingsCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<IPromotionCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<IPaymentMethodCacheService>()?.ClearCache();
    }
}