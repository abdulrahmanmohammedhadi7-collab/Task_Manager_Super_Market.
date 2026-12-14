using System.Net;
using System.Net.Http.Headers;
using Api.IntegrationTests.Simulation3M.Infrastructure;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Inferastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace Api.IntegrationTests.Simulation3M.Phases;

[Collection("IntegrationTests")]
[Trait("Category", "Sim3M")]
[Trait("Phase", "Phase2")]
public class Phase2EnvironmentVerificationTests : IClassFixture<SimulationWebApplicationFactory>
{
    private readonly SimulationWebApplicationFactory _factory;
    private readonly ITestOutputHelper _output;

    public Phase2EnvironmentVerificationTests(
        SimulationWebApplicationFactory factory,
        ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    // يفحص أن بيئة المحاكاة متصلة حصرياً بقاعدة الاختبار SuperMarketDB_Tests ومفعّل عليها RCSI وأن الساعة الوهمية تعمل دون كسر JWT
    [Fact]
    public async Task Phase2_EnvironmentSafetyGuard_Rcsi_Clock_And_Lookups_ShouldBeReady()
    {
        // 1) التحقق المباشر من اسم قاعدة البيانات الفعلية في SQL Server (ممنوع SuperMarketDB!)
        await using (var conn = new SqlConnection(SimulationWebApplicationFactory.SimulationConnectionString))
        {
            await conn.OpenAsync();
            await using var dbCmd = new SqlCommand("SELECT DB_NAME(), is_read_committed_snapshot_on FROM sys.databases WHERE name = DB_NAME();", conn);
            await using var reader = await dbCmd.ExecuteReaderAsync();
            (await reader.ReadAsync()).Should().BeTrue();

            string actualDbName = reader.GetString(0);
            bool isRcsiOn = reader.GetBoolean(1);

            actualDbName.Should().Be("SuperMarketDB_Tests", "ممنوع تماماً تشغيل المحاكاة على قاعدة البيانات الإنتاجية!");
            isRcsiOn.Should().BeTrue("يجب تفعيل READ_COMMITTED_SNAPSHOT ON على SuperMarketDB_Tests لمنع Read/Write Deadlocks!");
        }

        // 2) التحقق أن حارس الأمان يرفض الاتصال بـ SuperMarketDB الأساسية
        Action unsafeAttempt = () => SimulationWebApplicationFactory.EnforceTestDatabaseOnlyGuard(
            "Server=.;Database=SuperMarketDB;Trusted_Connection=True;TrustServerCertificate=True;");
        unsafeAttempt.Should().Throw<InvalidOperationException>();

        // 3) التحقق من عمل الساعة الوهمية عبر 3 أشهر دون كسر JWT Authentication
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clockFromDi = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>();
        var jwtProvider = scope.ServiceProvider.GetRequiredService<IJwtProvider>();

        _factory.Clock.SetLocalTime(new DateTime(2026, 2, 15, 10, 30, 0));
        clockFromDi.Now.Should().Be(new DateTime(2026, 2, 15, 10, 30, 0));
        clockFromDi.Today.Should().Be(new DateTime(2026, 2, 15));

        var admin = await db.Users.AsNoTracking().FirstAsync(u => u.IsActive);
        string token = jwtProvider.GenerateToken(admin, new List<string> { "VIEW_SETTINGS" });

        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var settingsRes = await client.GetAsync("/api/settings");
        settingsRes.StatusCode.Should().Be(HttpStatusCode.OK, "يجب أن يعمل JWT بشكل سليم حتى مع تقديم الساعة الوهمية!");

        // 4) التحقق من جاهزية الجداول المرجعية الأساسية في SuperMarketDB_Tests
        (await db.Currencies.AnyAsync(c => c.CurrencyId == CurrencyConsts.YER && c.IsBase && c.IsActive)).Should().BeTrue();
        (await db.Currencies.AnyAsync(c => c.CurrencyId == CurrencyConsts.SAR && c.IsActive)).Should().BeTrue();
        (await db.FinancialAccounts.AnyAsync(a => a.AccountId == SystemAccountConsts.MainCashAccountId && a.IsActive)).Should().BeTrue();
        (await db.TaxClasses.AnyAsync(t => t.IsActive)).Should().BeTrue();
        (await db.InventoryReasons.AnyAsync(r => r.IsSalesReturnAllowed && r.IsActive)).Should().BeTrue();
        (await db.InventoryReasons.AnyAsync(r => r.IsPurchaseReturnAllowed && r.IsActive)).Should().BeTrue();
        (await db.InventoryReasons.AnyAsync(r => r.IsAdjustmentAllowed && r.IsActive)).Should().BeTrue();
        (await db.PromoTypes.CountAsync(t => t.IsActive)).Should().BeGreaterThanOrEqualTo(3);

        // إعادة الساعة لبداية الشهر الأول
        _factory.Clock.SetLocalTime(new DateTime(2026, 1, 1, 8, 0, 0));

        _output.WriteLine("✅ Phase 2 PASSED: SuperMarketDB_Tests verified | RCSI=ON | SimulatedClock active | All lookups ready!");
    }
}