using Application.Interfaces.Services;
using Domain.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Respawn;
using Respawn.Graph;
using System.Net;

namespace Api.IntegrationTests.Infrastructure;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // 👇 عدّل اسم قاعدة البيانات هنا ليطابق اسم قاعدة الاختبار التي أنشأتها في SQL Server
    public const string TestConnectionString =
        "Server=.;Database=SuperMarketDB_Tests;Trusted_Connection=True;TrustServerCertificate=True;";

    private Respawner? _respawner;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.UseSetting("RateLimiting:GlobalPermitLimit", "10000");
        builder.UseSetting("RateLimiting:LoginPermitLimit", "1000");
        // تبديل قاعدة البيانات تلقائياً لقاعدة الاختبار (لا يلمس SuperMarketDB الأصلية أبداً!)
        builder.UseSetting("ConnectionStrings:DefaultConnection", TestConnectionString);
    }

    public async Task InitializeAsync()
    {
        // تشغيل الـ Host مرة واحدة للتأكد من سلامة تسجيل كل خدمات الـ DI
        _ = Services;

        // تهيئة Respawn لتنظيف الجداول الحركية فقط مع الإبقاء على الجداول المرجعية والـ Views والـ Sequences
        await using var connection = new SqlConnection(TestConnectionString);
        await connection.OpenAsync();

        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            CommandTimeout = 120,
            TablesToInclude = new Table[]
            {
                "PaymentAllocations",
                "CashTransactions",
                "PaymentBatches",
                "InventoryLogs",
                "InventoryBalances",
                "OrderReturnItems",
                "OrderReturns",
                "OrderDetails",
                "Orders",
                "PurchaseReturnItems",
                "PurchaseReturns",
                "PurchaseInvoiceDetails",
                "PurchaseInvoices",
                "TransferDetails",
                "TransferOrders",
                "Periods",
                "Customers",
                "PromotionItems",
                "PromotionRules",
                "Promotions",                
                "OpeningBalances"
            }
        });
    }

    public async Task ResetDatabaseAndCachesAsync()
    {
        if (_respawner != null)
        {
            await using var connection = new SqlConnection(TestConnectionString);
            await connection.OpenAsync();

            // تعطيل التريجرات مؤقتاً أثناء تنظيف قاعدة الاختبار فقط (لأن InventoryLogs محمية بتريجر منع الحذف)
            await using (var disableCmd = new SqlCommand("EXEC sp_MSforeachtable 'DISABLE TRIGGER ALL ON ?';", connection))
                await disableCmd.ExecuteNonQueryAsync();

            try
            {
                await _respawner.ResetAsync(connection);
            }
            finally
            {
                // إعادة تفعيل جميع التريجرات فوراً قبل بدء الاختبار لضمان اختبارها حقيقياً!
                await using var enableCmd = new SqlCommand("EXEC sp_MSforeachtable 'ENABLE TRIGGER ALL ON ?';", connection);
                await enableCmd.ExecuteNonQueryAsync();
            }
        }

        // مسح كل الكاشات في الذاكرة لمنع تسرب بيانات بين الاختبارات
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetService<IExchangeRateCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<ITaxCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<ICategoryCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<ISettingsCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<IPromotionCacheService>()?.ClearCache();
        scope.ServiceProvider.GetService<IPaymentMethodCacheService>()?.ClearCache();
    }

    public new Task DisposeAsync() => Task.CompletedTask;
}