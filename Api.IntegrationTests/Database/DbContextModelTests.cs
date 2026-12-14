using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Services;
using Domain.Constants;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Database;

public class DbContextModelTests : IntegrationTestBase
{
    public DbContextModelTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. يفحص ألا يحتوي AppDbContext على أي أعمدة وهمية (Shadow Properties)
    [Fact]
    public async Task AppDbContext_ShouldNotHaveAnyShadowProperties()
    {
        var shadowProps = await ExecuteDbContextAsync(db =>
        {
            var list = db.Model.GetEntityTypes()
                .SelectMany(et => et.GetProperties()
                    .Where(p => p.IsShadowProperty())
                    .Select(p => $"{et.ClrType.Name}.{p.Name}"))
                .OrderBy(x => x)
                .ToList();

            return Task.FromResult(list);
        });

        shadowProps.Should().BeEmpty(
            $"وُجدت أعمدة وهمية (Shadow Properties) سترمي Invalid column name في SQL: {string.Join(", ", shadowProps)}");
    }

    // 2. أشعة X-Ray شاملة: تفحص أن كل عمود معرف في EF Core موجود فعلاً في جداول و Views قاعدة SQL Server!
    [Fact]
    public async Task AppDbContext_AllMappedColumns_ShouldExistInSqlServer()
    {
        var sqlColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await using (var conn = new SqlConnection(CustomWebApplicationFactory.TestConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("SELECT TABLE_NAME, COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS", conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                sqlColumns.Add($"{reader.GetString(0)}.{reader.GetString(1)}");
            }
        }

        var missingInSql = await ExecuteDbContextAsync(db =>
        {
            var mismatches = new List<string>();
            foreach (var entityType in db.Model.GetEntityTypes())
            {
                string? tableName = entityType.GetTableName() ?? entityType.GetViewName();
                if (string.IsNullOrWhiteSpace(tableName)) continue;

                var storeObject = entityType.GetTableName() != null
                    ? StoreObjectIdentifier.Table(tableName, entityType.GetSchema())
                    : StoreObjectIdentifier.View(tableName, entityType.GetSchema());

                foreach (var prop in entityType.GetProperties())
                {
                    string? colName = prop.GetColumnName(storeObject);
                    if (string.IsNullOrWhiteSpace(colName)) continue;

                    if (!sqlColumns.Contains($"{tableName}.{colName}"))
                        mismatches.Add($"{entityType.ClrType.Name} -> [{tableName}].[{colName}]");
                }
            }

            return Task.FromResult(mismatches.OrderBy(x => x).ToList());
        });

        missingInSql.Should().BeEmpty(
            $"وُجدت أعمدة في EF Core غير موجودة في SQL Server: {string.Join(", ", missingInSql)}");
    }

    // 3. يفحص تطابق جميع ثوابت Domain.Constants مع الصفوف الحقيقية في جداول SQL Server المرجعية!
    [Fact]
    public async Task DomainConstants_ShouldMatchActualSqlServerLookupRows()
    {
        await ExecuteDbContextAsync(async db =>
        {
            // 1) العملات الأساسية (CurrencyConsts: YER=1, USD=2, SAR=3)
            var currencies = await db.Currencies.Where(c => c.IsActive).ToListAsync();
            currencies.Should().Contain(c => c.CurrencyId == CurrencyConsts.YER && c.IsBase);
            currencies.Should().Contain(c => c.CurrencyId == CurrencyConsts.USD && !c.IsBase);
            currencies.Should().Contain(c => c.CurrencyId == CurrencyConsts.SAR && !c.IsBase);

            // 2) أنواع الحسابات المالية (AccountTypeConsts: 1..4)
            var accountTypeIds = await db.AccountTypes.Where(t => t.IsActive).Select(t => t.AccountTypeId).ToListAsync();
            accountTypeIds.Should().Contain(new[]
            {
                AccountTypeConsts.Cash,
                AccountTypeConsts.Bank,
                AccountTypeConsts.Credit,
                AccountTypeConsts.Investment
            });

            // 3) الصندوق الرئيسي رقم 1 (SystemAccountConsts)
            var mainCash = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.AccountId == SystemAccountConsts.MainCashAccountId && a.IsActive);
            mainCash.Should().NotBeNull("الصندوق الرئيسي رقم 1 يجب أن يكون موجوداً ومفعلاً");
            mainCash!.AccountTypeId.Should().Be(AccountTypeConsts.Cash);

            // 4) طرق الدفع (PaymentMethodConsts: 1..3)
            var methodIds = await db.PaymentMethods.Where(m => m.IsActive).Select(m => m.MethodId).ToListAsync();
            methodIds.Should().Contain(new[]
            {
                PaymentMethodConsts.Cash,
                PaymentMethodConsts.BankTransfer,
                PaymentMethodConsts.CreditCard
            });

            // 5) حالات الدفع (PaymentStatusConsts: Paid=1, Credit=2, Partial=3)
            var paymentStatusIds = await db.PaymentStatuses.Where(s => s.IsActive).Select(s => s.PaymentStatusId).ToListAsync();
            paymentStatusIds.Should().Contain(new[]
            {
                PaymentStatusConsts.Paid,
                PaymentStatusConsts.Credit,
                PaymentStatusConsts.Partial
            });

            // 6) أسباب المخزون (InventoryReasonConsts: 1..6)
            var reasons = await db.InventoryReasons.Where(r => r.IsActive).ToListAsync();
            reasons.Select(r => r.ReasonTypeId).Should().Contain(new[]
            {
                InventoryReasonConsts.Sale,
                InventoryReasonConsts.ReturnIn,
                InventoryReasonConsts.TransferOut,
                InventoryReasonConsts.Purchase,
                InventoryReasonConsts.ReturnOut,
                InventoryReasonConsts.TransferIn
            });
            reasons.First(r => r.ReasonTypeId == InventoryReasonConsts.ReturnIn).IsSalesReturnAllowed.Should().BeTrue();

            // 7) أنواع العروض وأهدافها (PromoTypes + PromotionTargetConsts)
            var promoTypeNames = await db.PromoTypes.Where(t => t.IsActive).Select(t => t.TypeName).ToListAsync();
            promoTypeNames.Should().Contain(new[]
            {
                PromoTypes.PercentDiscount,
                PromoTypes.FixedDiscount,
                PromoTypes.BOGO
            });

            var targets = await db.PromotionTargets.Where(t => t.IsActive).ToDictionaryAsync(t => t.TargetId, t => t.TargetName);
            targets.Should().ContainKey(PromotionTargetConsts.All);
            targets.Should().ContainKey(PromotionTargetConsts.Category);
            targets.Should().ContainKey(PromotionTargetConsts.Product);
            targets[PromotionTargetConsts.Category].Should().ContainEquivalentOf("Category");
            targets[PromotionTargetConsts.Product].Should().ContainEquivalentOf("Product");

            // 8) التأكد من وجود دور نظام محمي واحد على الأقل (IsSystem = true)
            var hasSystemRole = await db.Roles.AnyAsync(r => r.IsSystem && r.IsActive);
            hasSystemRole.Should().BeTrue("يجب وجود دور نظام محمي (مدير النظام) مفعل في جدول الأدوار");

            // 9) الصلاحيات الحرجة في PermissionCodes
            var permCodes = await db.Permissions.Where(p => p.IsActive).Select(p => p.PermissionCode).ToListAsync();
            permCodes.Should().Contain(new[]
            {
                PermissionCodes.ViewAllOrders,
                PermissionCodes.ViewInactiveOrders,
                PermissionCodes.CreateOrderReturn
            });

            // 10) اتساق أنواع المواقع (LocationTypes) وأنواع الضرائب (TaxCalculationTypes) الموجودة في SQL
            var allowedLocationTypes = new[] { LocationTypes.Branch, LocationTypes.Warehouse };
            var locationTypes = await db.Locations.Where(l => l.IsActive).Select(l => l.LocationType).ToListAsync();
            locationTypes.Should().OnlyContain(t => allowedLocationTypes.Contains(t, StringComparer.OrdinalIgnoreCase));

            var allowedTaxTypes = new[] { TaxCalculationTypes.Percentage, TaxCalculationTypes.Fixed, TaxCalculationTypes.Exempt };
            var taxTypes = await db.TaxClasses.Where(t => t.IsActive).Select(t => t.CalculationType).ToListAsync();
            taxTypes.Should().OnlyContain(t => allowedTaxTypes.Contains(t, StringComparer.OrdinalIgnoreCase));
        });

        // 11) فحص مفاتيح الإعدادات عبر ISettingsCacheService الحقيقي (SettingKeys)
        using var scope = Factory.Services.CreateScope();
        var settingsCache = scope.ServiceProvider.GetRequiredService<ISettingsCacheService>();
        var activeSettings = await settingsCache.GetAllActiveAsync();

        activeSettings.Keys.Should().Contain(new[]
        {
            SettingKeys.StoreName,
            SettingKeys.StorePhone,
            SettingKeys.StoreAddress,
            SettingKeys.ReceiptFooter,
            SettingKeys.MaxReturnDays,
            SettingKeys.EnableRounding100,
            SettingKeys.BlindShiftClose,
            SettingKeys.DefaultMinStock
        });
    }
}