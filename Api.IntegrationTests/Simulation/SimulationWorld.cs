using System.Net.Http.Headers;
using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Simulation;

public sealed record SimCashier(int UserId, string Username, int RegisterId, HttpClient Client);
public sealed record SimProduct(int ProductId, int UnitId, decimal SalePrice, decimal BaseCost);

public sealed class SimulationWorld : IDisposable
{
    public int BranchLocationId { get; init; }
    public int SarBankAccountId { get; init; }
    public int WarehouseLocationId { get; init; }
    public int AdminUserId { get; init; }
    public string AdminUsername { get; init; } = null!;
    public HttpClient AdminClient { get; init; } = null!;

    public List<SimCashier> Cashiers { get; init; } = new();
    public List<SimProduct> Products { get; init; } = new();

    public int TightCreditCustomerId { get; init; }
    public decimal TightCreditLimit { get; init; }
    public List<int> CustomerIds { get; init; } = new();

    public int YerSupplierId { get; init; }
    public int SarSupplierId { get; init; }

    public int BankAccountId { get; init; }
    public int TreasuryAccountId { get; init; }
    public int CardAccountId { get; init; }

    public int ExpenseCategoryId { get; init; }
    public int SalesReturnReasonId { get; init; }
    public int PurchaseReturnReasonId { get; init; }
    public int AdjustmentReasonId { get; init; }
    public int PurchaseInvoiceTypeId { get; init; }

    public void Dispose()
    {
        AdminClient.Dispose();
        foreach (var c in Cashiers)
            c.Client.Dispose();
    }

    public static async Task<SimulationWorld> CreateAsync(CustomWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Inferastructure.Data.AppDbContext>();
        var jwtProvider = scope.ServiceProvider.GetRequiredService<IJwtProvider>();

        // 1) التأكد من وجود 4 مستخدمين نشطين (مدير/محاسب + 3 كاشيرات)
        var users = await db.Users.Where(u => u.IsActive).OrderBy(u => u.UserId).Take(4).ToListAsync();
        string baseHash = users[0].PasswordHash;
        int adminId = users[0].UserId;

        while (users.Count < 4)
        {
            var newUser = new User
            {
                Username = $"sim_user_{users.Count}_{Guid.NewGuid():N}"[..22],
                PasswordHash = baseHash,
                FailedLoginAttempts = 0,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };
            db.Users.Add(newUser);
            await db.SaveChangesAsync();
            users.Add(newUser);
        }

        // 2) فرع رئيسي + مخزن للتحويلات المخزنية
        var locations = await db.Locations.Where(l => l.IsActive).OrderBy(l => l.LocationId).ToListAsync();
        var branchLoc = locations.FirstOrDefault(l => l.LocationType == LocationTypes.Branch) ?? locations[0];
        var warehouseLoc = locations.FirstOrDefault(l => l.LocationId != branchLoc.LocationId);
        if (warehouseLoc == null)
        {
            warehouseLoc = new Location
            {
                LocationName = $"مخزن محاكاة-{Guid.NewGuid():N}"[..20],
                LocationType = LocationTypes.Warehouse,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };
            db.Locations.Add(warehouseLoc);
            await db.SaveChangesAsync();
        }

        // 3) 3 أجهزة كاشير في الفرع الرئيسي للعمل بالتوازي
        var branchRegisters = await db.Registers
            .Where(r => r.IsActive && r.LocationId == branchLoc.LocationId)
            .OrderBy(r => r.RegisterId)
            .Take(3)
            .ToListAsync();

        while (branchRegisters.Count < 3)
        {
            var reg = new Register
            {
                RegisterName = $"كاشير محاكاة {branchRegisters.Count + 1}-{Guid.NewGuid():N}"[..22],
                LocationId = branchLoc.LocationId,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };
            db.Registers.Add(reg);
            await db.SaveChangesAsync();
            branchRegisters.Add(reg);
        }

        // 4) التأكد من وجود سعر صرف فعّال للسعودي (SAR = 3)
        if (!await db.ExchangeRates.AnyAsync(e => e.CurrencyId == CurrencyConsts.SAR && e.IsCurrent && e.IsActive))
        {
            db.ExchangeRates.Add(new ExchangeRate
            {
                CurrencyId = CurrencyConsts.SAR,
                RateToLocal = 400m,
                EffectiveDate = DateTime.UtcNow.AddDays(-1),
                IsCurrent = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            });
            await db.SaveChangesAsync();
            scope.ServiceProvider.GetService<IExchangeRateCacheService>()?.ClearCache();
        }

        // 5) حسابات مالية: بنك + خزينة + بطاقة شبكة
        var bankAcc = new FinancialAccount
        {
            AccountName = $"بنك محاكاة-{Guid.NewGuid():N}"[..22],
            AccountTypeId = AccountTypeConsts.Bank,
            BaseCurrencyId = CurrencyConsts.YER,
            IsSystem = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = adminId,
            LastModified = DateTime.UtcNow,
            UserModified = adminId
        };

        var sarBankAcc = new FinancialAccount
        {
            AccountName = $"بنك سعودي محاكاة-{Guid.NewGuid():N}"[..22],
            AccountTypeId = AccountTypeConsts.Bank,
            BaseCurrencyId = CurrencyConsts.SAR,
            IsSystem = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = adminId,
            LastModified = DateTime.UtcNow,
            UserModified = adminId
        };
        var treasuryAcc = new FinancialAccount
        {
            AccountName = $"خزينة محاكاة-{Guid.NewGuid():N}"[..22],
            AccountTypeId = AccountTypeConsts.Cash,
            BaseCurrencyId = CurrencyConsts.YER,
            IsSystem = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = adminId,
            LastModified = DateTime.UtcNow,
            UserModified = adminId
        };
        var cardAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Credit);
        if (cardAcc == null)
        {
            cardAcc = new FinancialAccount
            {
                AccountName = $"شبكة محاكاة-{Guid.NewGuid():N}"[..22],
                AccountTypeId = AccountTypeConsts.Credit,
                BaseCurrencyId = CurrencyConsts.YER,
                IsSystem = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };
            db.FinancialAccounts.Add(cardAcc);
        }
        db.FinancialAccounts.AddRange(bankAcc, sarBankAcc, treasuryAcc);

        // 6) فئة مصروف + أسباب مخزون + نوع فاتورة شراء
        var expCat = await db.ExpenseCategories.FirstOrDefaultAsync(e => e.IsActive);
        if (expCat == null)
        {
            expCat = new ExpenseCategory
            {
                Name = "مصروفات محاكاة",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };
            db.ExpenseCategories.Add(expCat);
        }

        var salesRetReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed);
        var purRetReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsPurchaseReturnAllowed);
        var adjReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsAdjustmentAllowed);
        var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);

        // 7) 3 عملاء (العميل 1 سقف ائتمان ضيق 15,000 لاختبار الحماية المتزامنة، و 2 و 3 بأرصدة افتتاحية وسقف مفتوح)
        const decimal tightLimit = 15_000m;
        var cust1 = new Customer { Name = $"عميل سقف ضيق-{Guid.NewGuid():N}"[..24], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.YER, CreditLimit = tightLimit, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = adminId, LastModified = DateTime.UtcNow, UserModified = adminId };
        var cust2 = new Customer { Name = $"عميل جملة أ-{Guid.NewGuid():N}"[..24], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.YER, CreditLimit = 10_000_000m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = adminId, LastModified = DateTime.UtcNow, UserModified = adminId };
        var cust3 = new Customer { Name = $"عميل جملة ب-{Guid.NewGuid():N}"[..24], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.YER, CreditLimit = 10_000_000m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = adminId, LastModified = DateTime.UtcNow, UserModified = adminId };
        db.Customers.AddRange(cust1, cust2, cust3);

        // 8) موردان: مورد يمني (YER) ومورد سعودي (SAR)
        var suppYer = new Supplier { Name = $"مورد يمني-{Guid.NewGuid():N}"[..22], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.YER, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = adminId, LastModified = DateTime.UtcNow, UserModified = adminId };
        var suppSar = new Supplier { Name = $"مورد سعودي-{Guid.NewGuid():N}"[..22], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = CurrencyConsts.SAR, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = adminId, LastModified = DateTime.UtcNow, UserModified = adminId };
        db.Suppliers.AddRange(suppYer, suppSar);

        await db.SaveChangesAsync();

        // أرصدة افتتاحية قبل يومين لعميلين وموردين لاختبار FIFO مع الافتتاحي!
        db.OpeningBalances.AddRange(
            new OpeningBalance { CustomerId = cust2.CustomerId, CurrencyId = CurrencyConsts.YER, Amount = 4_000m, IsActive = true, CreatedAt = DateTime.UtcNow.AddDays(-2), CreatedBy = adminId, LastModified = DateTime.UtcNow.AddDays(-2), UserModified = adminId },
            new OpeningBalance { CustomerId = cust3.CustomerId, CurrencyId = CurrencyConsts.YER, Amount = 6_000m, IsActive = true, CreatedAt = DateTime.UtcNow.AddDays(-2), CreatedBy = adminId, LastModified = DateTime.UtcNow.AddDays(-2), UserModified = adminId },
            new OpeningBalance { SupplierId = suppYer.SupplierId, CurrencyId = CurrencyConsts.YER, Amount = 10_000m, IsActive = true, CreatedAt = DateTime.UtcNow.AddDays(-2), CreatedBy = adminId, LastModified = DateTime.UtcNow.AddDays(-2), UserModified = adminId },
            new OpeningBalance { SupplierId = suppSar.SupplierId, CurrencyId = CurrencyConsts.SAR, Amount = 25m, IsActive = true, CreatedAt = DateTime.UtcNow.AddDays(-2), CreatedBy = adminId, LastModified = DateTime.UtcNow.AddDays(-2), UserModified = adminId });

        // 9) 6 منتجات بتكاليف وأسعار متنوعة (المخزون يبدأ من 0 وسيُورّد 100% عبر POST /api/purchases لتطابق InventoryLogs التام!)
        var categories = await db.Categories.Where(c => c.IsActive).Take(2).ToListAsync();
        var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);

        var productSpecs = new[]
        {
            (Sale: 500m, Cost: 300m),
            (Sale: 1_000m, Cost: 650m),
            (Sale: 1_500m, Cost: 1_000m),
            (Sale: 2_000m, Cost: 1_400m),
            (Sale: 800m, Cost: 500m),
            (Sale: 1_200m, Cost: 800m)
        };

        var simProducts = new List<SimProduct>();
        for (int i = 0; i < productSpecs.Length; i++)
        {
            var cat = categories[i % categories.Count];
            var prod = new Product
            {
                Name = $"صنف محاكاة {i + 1}-{Guid.NewGuid():N}"[..24],
                CategoryId = cat.CategoryId,
                TaxClassId = taxClass.TaxClassId,
                MinStockLevel = 5m,
                IsReturnable = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };
            db.Products.Add(prod);
            await db.SaveChangesAsync();

            var unit = new ProductUnit
            {
                ProductId = prod.ProductId,
                UnitName = "حبة",
                Barcode = $"SM{i}-{Guid.NewGuid():N}"[..16],
                PiecesPerUnit = 1m,
                CurrencyId = CurrencyConsts.YER,
                SalePrice = productSpecs[i].Sale,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            db.ProductPriceHistories.Add(new ProductPriceHistory
            {
                UnitId = unit.UnitId,
                EffectivePrice = productSpecs[i].Sale,
                EffectiveCost = productSpecs[i].Cost,
                ChangeDate = DateTime.UtcNow.AddDays(-2),
                IsCurrent = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            });

            simProducts.Add(new SimProduct(prod.ProductId, unit.UnitId, productSpecs[i].Sale, productSpecs[i].Cost));
        }

        await db.SaveChangesAsync();

        // 10) تجهيز HttpClients المستقلة لكل ممثل (3 كاشيرات + مدير/محاسب)
        string[] allSimPermissions =
        {
            "OPEN_PERIOD", "CLOSE_PERIOD", "FORCE_CLOSE_PERIOD",
            "CREATE_ORDER", "CANCEL_ORDER", "CREATE_ORDER_RETURN", "CANCEL_ORDER_RETURN",
            "CREATE_PURCHASE_INVOICE", "CANCEL_PURCHASE_INVOICE", "CREATE_PURCHASE_RETURN", "CANCEL_PURCHASE_RETURN",
            "CREATE_TRANSFER_ORDER", "CANCEL_TRANSFER_ORDER", "ADJUST_INVENTORY_STOCK",
            "CREATE_CUSTOMER_RECEIPT", "CREATE_SUPPLIER_PAYMENT", "CANCEL_PAYMENT_BATCH",
            "CREATE_EXPENSE", "TRANSFER_CASH", "RECORD_CAPITAL_MOVEMENT", "CANCEL_CASH_TRANSACTION",
            "VIEW_SALES_SUMMARY_REPORT", "VIEW_SALES_BY_PRODUCT_REPORT", "VIEW_PROFIT_AND_LOSS_REPORT",
            "VIEW_CUSTOMER_STATEMENT_REPORT", "VIEW_SUPPLIER_STATEMENT_REPORT", "VIEW_ACCOUNT_STATEMENT_REPORT",
            "VIEW_CASHIER_VARIANCE_REPORT", "VIEW_AUDIT_REPORTS", "VIEW_INVENTORY_REPORTS"
        };

        HttpClient MakeClient(User u)
        {
            var c = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });
            string token = jwtProvider.GenerateToken(u, allSimPermissions.ToList());
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return c;
        }

        var cashiers = new List<SimCashier>
        {
            new(users[1].UserId, users[1].Username, branchRegisters[0].RegisterId, MakeClient(users[1])),
            new(users[2].UserId, users[2].Username, branchRegisters[1].RegisterId, MakeClient(users[2])),
            new(users[3].UserId, users[3].Username, branchRegisters[2].RegisterId, MakeClient(users[3]))
        };

        return new SimulationWorld
        {
            BranchLocationId = branchLoc.LocationId,
            WarehouseLocationId = warehouseLoc.LocationId,
            AdminUserId = users[0].UserId,
            AdminUsername = users[0].Username,
            AdminClient = MakeClient(users[0]),
            Cashiers = cashiers,
            Products = simProducts,
            TightCreditCustomerId = cust1.CustomerId,
            TightCreditLimit = tightLimit,
            CustomerIds = new List<int> { cust1.CustomerId, cust2.CustomerId, cust3.CustomerId },
            YerSupplierId = suppYer.SupplierId,
            SarSupplierId = suppSar.SupplierId,
            BankAccountId = bankAcc.AccountId,
            TreasuryAccountId = treasuryAcc.AccountId,
            CardAccountId = cardAcc.AccountId,
            ExpenseCategoryId = expCat.ExpenseCategoryId,
            SalesReturnReasonId = salesRetReason.ReasonTypeId,
            PurchaseReturnReasonId = purRetReason.ReasonTypeId,
            AdjustmentReasonId = adjReason.ReasonTypeId,
            PurchaseInvoiceTypeId = invType.InvoiceTypeId,
            SarBankAccountId = sarBankAcc.AccountId
        };
    }
}