using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Api.IntegrationTests.Purchases;

public class PurchasesIntegrationTests : IntegrationTestBase
{
    public PurchasesIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. رحلة شراء بعملة أجنبية مع بونص ودفع جزئي بنكي -> فحص IAS 2 للمتوسط المرجّح وتوريد المخزون و View_SupplierOutstandingInvoices بالعملة الأجنبية
    [Fact]
    public async Task CreatePurchaseInvoice_ForeignCurrencyWithBonusAndPartialPayment_ShouldUpdateWacStockAndSupplierView()
    {
        // Arrange: تجهيز مورد، منتج + وحدة أساسية برصيد قديم 10 وتكلفة 500، عملة أجنبية، وحساب بنكي برصيد 1,000,000 يمني
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var location = await db.Locations.FirstAsync(l => l.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var foreignCurrency = await db.Currencies.FirstAsync(c => c.IsActive && !c.IsBase);

            var bankAcc = new FinancialAccount
            {
                AccountName = $"بنك أجنبي {Guid.NewGuid():N}"[..22],
                AccountTypeId = AccountTypeConsts.Bank,
                BaseCurrencyId = foreignCurrency.CurrencyId,
                IsSystem = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.FinancialAccounts.Add(bankAcc);
            await db.SaveChangesAsync();

            db.CashTransactions.Add(new CashTransaction
            {
                AccountId = bankAcc.AccountId,
                MethodId = PaymentMethodConsts.BankTransfer,
                CurrencyId = foreignCurrency.CurrencyId,
                OriginalAmount = 10_000m,
                ExchangeRateUsed = 140m,
                AmountYer = 1_400_000m,
                TransactionType = TransactionTypes.Capital,
                CashFlowDirection = CashFlowDirections.In,
                IsIncome = true,
                TransactionDate = DateTime.UtcNow.AddDays(-1),
                ReferenceNumber = $"CAP-{Guid.NewGuid():N}"[..16],
                Notes = "تمويل حساب بنك أجنبي",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            // تمويل الحساب البنكي برصيد 1,000,000 يمني عبر حركة رأس مال
            db.CashTransactions.Add(new CashTransaction
            {
                ReferenceNumber = $"CAP-{Guid.NewGuid():N}"[..16],
                CurrencyId = CurrencyConsts.YER,
                MethodId = PaymentMethodConsts.BankTransfer,
                AccountId = bankAcc.AccountId,
                TransactionType = TransactionTypes.Capital,
                CashFlowDirection = CashFlowDirections.In,
                IsIncome = true,
                OriginalAmount = 1_000_000m,
                ExchangeRateUsed = 1m,
                AmountYer = 1_000_000m,
                TransactionDate = DateTime.UtcNow.AddHours(-2),
                Notes = "رصيد افتتاحي للاختبار",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            var supplier = new Supplier
            {
                Name = $"مورد أجنبي {Guid.NewGuid():N}"[..25],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = foreignCurrency.CurrencyId,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Suppliers.Add(supplier);

            var product = new Product
            {
                Name = $"منتج شراء {Guid.NewGuid():N}"[..25],
                CategoryId = category.CategoryId,
                TaxClassId = taxClass.TaxClassId,
                MinStockLevel = 5m,
                IsReturnable = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var unit = new ProductUnit
            {
                ProductId = product.ProductId,
                UnitName = "حبة",
                Barcode = $"PUR-{Guid.NewGuid():N}"[..16],
                PiecesPerUnit = 1m,
                CurrencyId = CurrencyConsts.YER,
                SalePrice = 1_000m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            // مخزون قديم: 10 حبات بتكلفة قديمة 500 يمني للحبة
            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = location.LocationId,
                ProductId = product.ProductId,
                Quantity = 10m,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            db.ProductPriceHistories.Add(new ProductPriceHistory
            {
                UnitId = unit.UnitId,
                EffectivePrice = 1_000m,
                EffectiveCost = 500m,
                ChangeDate = DateTime.UtcNow.AddDays(-5),
                IsCurrent = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            await db.SaveChangesAsync();

            return new
            {
                user.UserId,
                user.Username,
                location.LocationId,
                invType.InvoiceTypeId,
                supplier.SupplierId,
                foreignCurrency.CurrencyId,
                product.ProductId,
                unit.UnitId,
                BankAccountId = bankAcc.AccountId
            };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_PURCHASE_INVOICE", "VIEW_PURCHASE_INVOICE_DETAILS", "VIEW_SUPPLIER_UNPAID_INVOICES");

        // Act: شراء 10 حبات + 2 بونص بسعر 5 (عملة أجنبية) وصرف 140 -> الإجمالي = 50 عملة أجنبية (= 7,000 يمني)
        // دفع فوري من البنك = 20 عملة أجنبية -> الدين المتبقي = 30 عملة أجنبية
        string bankRef = $"PUR-TR-{Guid.NewGuid():N}"[..18];
        var res = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = seed.CurrencyId,
            ExchangeRate = 140m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = $"SUP-{Guid.NewGuid():N}"[..12],
            Notes = "شراء بعملة أجنبية مع بونص",
            Items = new[]
            {
                new { UnitId = seed.UnitId, Quantity = 10m, BonusQuantity = 2m, UnitPrice = 5m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null }
            },
            Payments = new[]
            {
                new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankAccountId, Amount = 20m, ReferenceNumber = bankRef }
            }
        });

        var body = await res.Content.ReadAsStringAsync();
        res.StatusCode.Should().Be(HttpStatusCode.Created, $"فشل إنشاء فاتورة المشتريات: {body}");
        string invoiceNo = JsonDocument.Parse(body).RootElement.GetProperty("data").GetString()!;
        invoiceNo.Should().StartWith("PUR-");

        // Assert 1: فحص SQL Server (المخزون، المتوسط المرجّح IAS 2، وتاريخ الأسعار، و View_SupplierOutstandingInvoices)
        await ExecuteDbContextAsync(async db =>
        {
            var inv = await db.PurchaseInvoices.FirstAsync(i => i.InvoiceNumber == invoiceNo);
            inv.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);
            inv.TotalAmount.Should().Be(50m);

            // المخزون: 10 قديم + 10 مشتراة + 2 بونص = 22
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(22m);

            // المتوسط المرجح (IAS 2): ((10 × 500) + 7000) / (10 + 12) = 12000 / 22 = 545.4545
            var currentPrice = await db.ProductPriceHistories.SingleAsync(p => p.UnitId == seed.UnitId && p.IsCurrent && p.IsActive);
            currentPrice.EffectiveCost.Should().Be(545.4545m);
            currentPrice.EffectivePrice.Should().Be(1_000m); // لم يتغير سعر البيع!

            // View_SupplierOutstandingInvoices بالعملة الأجنبية
            var view = await db.ViewSupplierOutstandingInvoices.SingleAsync(v => v.InvoiceID == inv.InvoiceId);
            view.OriginalTotalAmount.Should().Be(50m);
            view.PreviouslyPaidAmount.Should().Be(20m);
            view.RemainingDebtAmount.Should().Be(30m);
        });

        // Assert 2: فحص مسارات GET
        (await Client.GetAsync($"/api/suppliers/{seed.SupplierId}/unpaid-invoices?currencyId={seed.CurrencyId}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 2. دورة مرتجع المشتريات يتجاوز الدين (تصفير الدين + استرداد بنكي) -> منع إلغاء الفاتورة 409 -> إلغاء المرتجع -> إلغاء الفاتورة
    [Fact]
    public async Task PurchaseReturn_ExceedingDebt_ThenCancelReturn_ThenCancelInvoice_ShouldSyncBalancesAndSqlViews()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var location = await db.Locations.FirstAsync(l => l.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var retReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsPurchaseReturnAllowed);

            var bankAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Bank);
            if (bankAcc == null)
            {
                bankAcc = new FinancialAccount
                {
                    AccountName = $"بنك مرتجع {Guid.NewGuid():N}"[..20],
                    AccountTypeId = AccountTypeConsts.Bank,
                    BaseCurrencyId = CurrencyConsts.YER,
                    IsSystem = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.FinancialAccounts.Add(bankAcc);
                await db.SaveChangesAsync();
            }

            db.CashTransactions.Add(new CashTransaction
            {
                ReferenceNumber = $"CAP-{Guid.NewGuid():N}"[..16],
                CurrencyId = CurrencyConsts.YER,
                MethodId = PaymentMethodConsts.BankTransfer,
                AccountId = bankAcc.AccountId,
                TransactionType = TransactionTypes.Capital,
                CashFlowDirection = CashFlowDirections.In,
                IsIncome = true,
                OriginalAmount = 500_000m,
                ExchangeRateUsed = 1m,
                AmountYer = 500_000m,
                TransactionDate = DateTime.UtcNow.AddHours(-2),
                Notes = "رصيد بنك للاختبار",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            var supplier = new Supplier
            {
                Name = $"مورد مرتجع {Guid.NewGuid():N}"[..25],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Suppliers.Add(supplier);

            var product = new Product
            {
                Name = $"منتج مرتجع {Guid.NewGuid():N}"[..25],
                CategoryId = category.CategoryId,
                TaxClassId = taxClass.TaxClassId,
                MinStockLevel = 5m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var unit = new ProductUnit
            {
                ProductId = product.ProductId,
                UnitName = "حبة",
                Barcode = $"PR-{Guid.NewGuid():N}"[..16],
                PiecesPerUnit = 1m,
                CurrencyId = CurrencyConsts.YER,
                SalePrice = 200m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, location.LocationId, invType.InvoiceTypeId, supplier.SupplierId, product.ProductId, unit.UnitId, retReason.ReasonTypeId, BankAccountId = bankAcc.AccountId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_PURCHASE_INVOICE", "CANCEL_PURCHASE_INVOICE", "CREATE_PURCHASE_RETURN", "CANCEL_PURCHASE_RETURN", "VIEW_PURCHASE_RETURN_DETAILS");

        // 1) إنشاء فاتورة مشتريات باليمني: 10 حبات × 100 = 1,000، دفع فوري 600 بنكي -> الدين المتبقي = 400 (Partial)
        var purRes = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = (string?)null,
            Notes = "شراء جزئي للمرتجع",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankAccountId, Amount = 600m, ReferenceNumber = $"P-{Guid.NewGuid():N}"[..14] } }
        });
        purRes.StatusCode.Should().Be(HttpStatusCode.Created, await purRes.Content.ReadAsStringAsync());
        string purNo = JsonDocument.Parse(await purRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var invInfo = await ExecuteDbContextAsync(async db =>
        {
            var inv = await db.PurchaseInvoices.Include(i => i.PurchaseInvoiceDetails).FirstAsync(i => i.InvoiceNumber == purNo);
            return new { inv.InvoiceId, DetailId = inv.PurchaseInvoiceDetails.First().DetailId };
        });

        // 2) مرتجع مشتريات لـ 8 حبات (800 ريال > الدين 400) -> يطفئ الدين (Paid) ويسترد 400 ريال لحساب البنك!
        var retRes = await Client.PostAsJsonAsync("/api/purchases/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PurchaseInvoiceId = invInfo.InvoiceId,
            LocationId = seed.LocationId,
            PeriodId = (int?)null,
            CashRefundAccountId = seed.BankAccountId,
            CashRefundMethodId = PaymentMethodConsts.BankTransfer,
            CashRefundReferenceNumber = $"PR-REF-{Guid.NewGuid():N}"[..16],
            Notes = "مرتجع أكبر من الدين",
            Items = new[] { new { DetailId = invInfo.DetailId, ReasonTypeId = seed.ReasonTypeId, QuantityReturned = 8m } }
        });
        var retBody = await retRes.Content.ReadAsStringAsync();
        retRes.StatusCode.Should().Be(HttpStatusCode.Created, $"فشل مرتجع المشتريات: {retBody}");
        string retNo = JsonDocument.Parse(retBody).RootElement.GetProperty("data").GetString()!;
        retNo.Should().StartWith("PRET-");


        int retId = await ExecuteDbContextAsync(async db =>
        {
            var inv = await db.PurchaseInvoices.FirstAsync(i => i.InvoiceId == invInfo.InvoiceId);
            inv.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);

            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(2m); // 10 - 8

            (await db.ViewSupplierOutstandingInvoices.AnyAsync(v => v.InvoiceID == invInfo.InvoiceId)).Should().BeFalse();

            var ret = await db.PurchaseReturns.FirstAsync(r => r.ReturnNumber == retNo);
            var cashIn = await db.CashTransactions.SingleAsync(c => c.PurchaseReturnId == ret.PurchaseReturnId && c.IsActive);
            cashIn.TransactionType.Should().Be(TransactionTypes.Receipt);
            cashIn.AmountYer.Should().Be(400m);

            return ret.PurchaseReturnId;
        });

      

        // 4) إلغاء مرتجع المشتريات -> يعود المخزون لـ 10 وتعود الفاتورة Partial بدين 400 في SQL View
        var cancelRetRes = await Client.PutAsJsonAsync($"/api/purchases/returns/{retId}/cancel", new { Reason = "إلغاء المرتجع" });
        cancelRetRes.StatusCode.Should().Be(HttpStatusCode.OK, await cancelRetRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var inv = await db.PurchaseInvoices.FirstAsync(i => i.InvoiceId == invInfo.InvoiceId);
            inv.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);

            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(10m);

            var view = await db.ViewSupplierOutstandingInvoices.SingleAsync(v => v.InvoiceID == invInfo.InvoiceId);
            view.RemainingDebtAmount.Should().Be(400m);
        });

        // 5) إلغاء فاتورة المشتريات بالكامل -> يصفر المخزون ويعطّل الدفعة الفورية
        var cancelInvRes = await Client.PutAsJsonAsync($"/api/purchases/{invInfo.InvoiceId}/cancel", new { Reason = "إلغاء الفاتورة" });
        cancelInvRes.StatusCode.Should().Be(HttpStatusCode.OK, await cancelInvRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(0m);

            (await db.ViewSupplierOutstandingInvoices.AnyAsync(v => v.InvoiceID == invInfo.InvoiceId)).Should().BeFalse();
        });
    }

    // 3. رحلة سداد المورد FIFO (رصيد افتتاحي + فاتورتين آجلتين) ثم إلغاء حزمة السداد ومطابقة View_SupplierOutstandingInvoices
    [Fact]
    public async Task SupplierPayment_FifoAcrossOpeningBalanceAndTwoInvoices_ThenCancelBatch_ShouldSyncStatusesAndViews()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var location = await db.Locations.FirstAsync(l => l.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);

            var bankAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Bank);
            if (bankAcc == null)
            {
                bankAcc = new FinancialAccount
                {
                    AccountName = $"بنك FIFO {Guid.NewGuid():N}"[..20],
                    AccountTypeId = AccountTypeConsts.Bank,
                    BaseCurrencyId = CurrencyConsts.YER,
                    IsSystem = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.FinancialAccounts.Add(bankAcc);
                await db.SaveChangesAsync();
            }

            db.CashTransactions.Add(new CashTransaction
            {
                ReferenceNumber = $"CAP-{Guid.NewGuid():N}"[..16],
                CurrencyId = CurrencyConsts.YER,
                MethodId = PaymentMethodConsts.BankTransfer,
                AccountId = bankAcc.AccountId,
                TransactionType = TransactionTypes.Capital,
                CashFlowDirection = CashFlowDirections.In,
                IsIncome = true,
                OriginalAmount = 500_000m,
                ExchangeRateUsed = 1m,
                AmountYer = 500_000m,
                TransactionDate = DateTime.UtcNow.AddHours(-2),
                Notes = "رصيد FIFO",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            var supplier = new Supplier
            {
                Name = $"مورد FIFO {Guid.NewGuid():N}"[..25],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Suppliers.Add(supplier);

            var product = new Product
            {
                Name = $"منتج FIFO {Guid.NewGuid():N}"[..25],
                CategoryId = category.CategoryId,
                TaxClassId = taxClass.TaxClassId,
                MinStockLevel = 5m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var unit = new ProductUnit
            {
                ProductId = product.ProductId,
                UnitName = "حبة",
                Barcode = $"PF-{Guid.NewGuid():N}"[..16],
                PiecesPerUnit = 1m,
                CurrencyId = CurrencyConsts.YER,
                SalePrice = 200m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.ProductUnits.Add(unit);

            // رصيد افتتاحي للمورد = 300 يمني
            db.OpeningBalances.Add(new OpeningBalance
            {
                SupplierId = supplier.SupplierId,
                CurrencyId = CurrencyConsts.YER,
                Amount = 300m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, location.LocationId, invType.InvoiceTypeId, supplier.SupplierId, unit.UnitId, BankAccountId = bankAcc.AccountId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_PURCHASE_INVOICE", "CREATE_SUPPLIER_PAYMENT", "CANCEL_PAYMENT_BATCH");

        // 1) إنشاء فاتورتين آجلتين: الأولى 500، الثانية 400
        var p1 = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = (string?)null,
            Notes = "آجل 1",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 5m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        p1.StatusCode.Should().Be(HttpStatusCode.Created, await p1.Content.ReadAsStringAsync());
        string invNo1 = JsonDocument.Parse(await p1.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var p2 = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = (string?)null,
            Notes = "آجل 2",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 4m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        p2.StatusCode.Should().Be(HttpStatusCode.Created, await p2.Content.ReadAsStringAsync());
        string invNo2 = JsonDocument.Parse(await p2.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var ids = await ExecuteDbContextAsync(async db => new
        {
            Inv1Id = (await db.PurchaseInvoices.FirstAsync(i => i.InvoiceNumber == invNo1)).InvoiceId,
            Inv2Id = (await db.PurchaseInvoices.FirstAsync(i => i.InvoiceNumber == invNo2)).InvoiceId
        });

        // 2) سداد 900 ريال للمورد (FIFO): يطفئ الافتتاحي 300 + كامل الفاتورة1 (500 -> Paid) + 100 من الفاتورة2 (Partial -> يتبقى 300)
        var payRes = await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/payments", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            Notes = "سداد FIFO",
            Payments = new[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankAccountId, Amount = 900m, ReferenceNumber = $"SP-{Guid.NewGuid():N}"[..14] } },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        });
        var payBody = await payRes.Content.ReadAsStringAsync();
        payRes.StatusCode.Should().Be(HttpStatusCode.Created, $"فشل سداد المورد: {payBody}");
        int batchId = JsonDocument.Parse(payBody).RootElement.GetProperty("data").GetProperty("paymentBatchId").GetInt32();

        await ExecuteDbContextAsync(async db =>
        {
            (await db.PurchaseInvoices.FirstAsync(i => i.InvoiceId == ids.Inv1Id)).PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
            (await db.PurchaseInvoices.FirstAsync(i => i.InvoiceId == ids.Inv2Id)).PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);

            (await db.ViewSupplierOutstandingInvoices.AnyAsync(v => v.InvoiceID == ids.Inv1Id)).Should().BeFalse();
            (await db.ViewSupplierOutstandingInvoices.SingleAsync(v => v.InvoiceID == ids.Inv2Id)).RemainingDebtAmount.Should().Be(300m);
        });

        // 3) إلغاء حزمة السداد -> تعود الفاتورتان إلى Credit بديونهما الكاملة (500 و 400)
        var cancelBatchRes = await Client.PutAsJsonAsync($"/api/paymentbatches/{batchId}/cancel", new { Reason = "إلغاء سداد مورد" });
        cancelBatchRes.StatusCode.Should().Be(HttpStatusCode.OK, await cancelBatchRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            (await db.PurchaseInvoices.FirstAsync(i => i.InvoiceId == ids.Inv1Id)).PaymentStatusId.Should().Be(PaymentStatusConsts.Credit);
            (await db.PurchaseInvoices.FirstAsync(i => i.InvoiceId == ids.Inv2Id)).PaymentStatusId.Should().Be(PaymentStatusConsts.Credit);
            (await db.ViewSupplierOutstandingInvoices.SingleAsync(v => v.InvoiceID == ids.Inv1Id)).RemainingDebtAmount.Should().Be(500m);
            (await db.ViewSupplierOutstandingInvoices.SingleAsync(v => v.InvoiceID == ids.Inv2Id)).RemainingDebtAmount.Should().Be(400m);
        });
    }

    // 4. الأمان (401/403) + شراء بدفع مختلط (كاش من درج الوردية + تحويل بنكي + شبكة) + منع الإلغاء بعد إغلاق الوردية (409)
    [Fact]
    public async Task Purchase_Security_MixedPaymentWithDrawer_And_BlockCancelAfterPeriodClosed_ShouldWorkOnSql()
    {
        // 1) 401 بدون توكن
        ClearAuth();
        (await Client.PostAsJsonAsync("/api/purchases", new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 2) 403 بدون صلاحية CREATE_PURCHASE_INVOICE
        AuthenticateAs(1, "viewer", "VIEW_ALL_PURCHASE_INVOICES");
        var forbiddenRes = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = 1,
            SupplierId = 1,
            LocationId = 1,
            CurrencyId = 1,
            Items = new[] { new { UnitId = 1, Quantity = 1m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m } }
        });
        forbiddenRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 3) تجهيز بيئة الشراء المختلط (وردية مفتوحة، بنك، شبكة، رصيد في الدرج والبنك والشبكة)
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);

            var bankAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Bank)
                ?? db.FinancialAccounts.Add(new FinancialAccount { AccountName = "بنك مختلط", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 1, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId }).Entity;
            var cardAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Credit)
                ?? db.FinancialAccounts.Add(new FinancialAccount { AccountName = "شبكة مختلط", AccountTypeId = AccountTypeConsts.Credit, BaseCurrencyId = 1, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId }).Entity;
            await db.SaveChangesAsync();

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية شراء مختلط",
                StartDate = DateTime.UtcNow.AddHours(-1),
                OpenedByUserId = user.UserId,
                OpeningCashYer = 50_000m,
                IsClosed = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Periods.Add(period);
            await db.SaveChangesAsync();

            // تمويل الدرج والبنك والشبكة
            db.CashTransactions.AddRange(
                new CashTransaction { PeriodId = period.PeriodId, CurrencyId = 1, MethodId = PaymentMethodConsts.Cash, AccountId = 1, TransactionType = TransactionTypes.Capital, CashFlowDirection = CashFlowDirections.In, IsIncome = true, OriginalAmount = 100_000m, ExchangeRateUsed = 1m, AmountYer = 100_000m, Notes = "تمويل درج", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new CashTransaction { CurrencyId = 1, MethodId = PaymentMethodConsts.BankTransfer, AccountId = bankAcc.AccountId, TransactionType = TransactionTypes.Capital, CashFlowDirection = CashFlowDirections.In, IsIncome = true, OriginalAmount = 100_000m, ExchangeRateUsed = 1m, AmountYer = 100_000m, ReferenceNumber = $"B-{Guid.NewGuid():N}"[..12], Notes = "تمويل بنك", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new CashTransaction { CurrencyId = 1, MethodId = PaymentMethodConsts.CreditCard, AccountId = cardAcc.AccountId, TransactionType = TransactionTypes.Capital, CashFlowDirection = CashFlowDirections.In, IsIncome = true, OriginalAmount = 100_000m, ExchangeRateUsed = 1m, AmountYer = 100_000m, ReferenceNumber = $"C-{Guid.NewGuid():N}"[..12], Notes = "تمويل شبكة", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            var supplier = new Supplier { Name = $"مورد مختلط {Guid.NewGuid():N}"[..25], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = 1, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Suppliers.Add(supplier);

            var product = new Product { Name = $"منتج مختلط {Guid.NewGuid():N}"[..25], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 5m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var unit = new ProductUnit { ProductId = product.ProductId, UnitName = "حبة", Barcode = $"PM-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = 1, SalePrice = 200m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, register.LocationId, invType.InvoiceTypeId, supplier.SupplierId, unit.UnitId, period.PeriodId, BankId = bankAcc.AccountId, CardId = cardAcc.AccountId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_PURCHASE_INVOICE", "CANCEL_PURCHASE_INVOICE", "CLOSE_PERIOD");

        // 4) شراء فاتورة بـ 1,000 وسدادها بـ 3 طرق معاً (200 كاش + 500 بنك + 300 بطاقة = 1,000 Paid)
        var res = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = seed.PeriodId,
            SupplierInvoiceNo = (string?)null,
            Notes = "شراء مختلط ثلاثي",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 10m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = new object[]
            {
                new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, Amount = 200m, ReferenceNumber = (string?)null },
                new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankId, Amount = 500m, ReferenceNumber = $"BT-{Guid.NewGuid():N}"[..12] },
                new { MethodId = PaymentMethodConsts.CreditCard, AccountId = seed.CardId, Amount = 300m, ReferenceNumber = $"CT-{Guid.NewGuid():N}"[..12] }
            }
        });
        res.StatusCode.Should().Be(HttpStatusCode.Created, await res.Content.ReadAsStringAsync());
        string invNo = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        int invoiceId = await ExecuteDbContextAsync(async db =>
        {
            var inv = await db.PurchaseInvoices.FirstAsync(i => i.InvoiceNumber == invNo);
            inv.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);
            (await db.CashTransactions.CountAsync(c => c.PurchaseInvoiceId == inv.InvoiceId && c.IsActive)).Should().Be(3);
            return inv.InvoiceId;
        });

        // 5) إغلاق الوردية -> ثم محاولة إلغاء الفاتورة يجب أن تُرفض بـ 409 حفاظاً على جرد الدرج المغلق!
        var closeRes = await Client.PostAsJsonAsync($"/api/periods/{seed.PeriodId}/close", new { ActualCashYER = 149_800m, ClosingNotes = "إغلاق" });
        closeRes.StatusCode.Should().Be(HttpStatusCode.OK, await closeRes.Content.ReadAsStringAsync());

        var cancelAfterClose = await Client.PutAsJsonAsync($"/api/purchases/{invoiceId}/cancel", new { Reason = "محاولة بعد إغلاق الوردية" });
        cancelAfterClose.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // 5. التزامن الحقيقي (Idempotency) على المشتريات + منع إلغاء فاتورة شراء عليها سند سداد لاحق (409)
    [Fact]
    public async Task Purchase_ConcurrentIdempotency_And_BlockCancelWithSubsequentPayment_ShouldProtectData()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var location = await db.Locations.FirstAsync(l => l.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);

            var bankAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Bank)
                ?? db.FinancialAccounts.Add(new FinancialAccount { AccountName = "بنك تزامن", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 1, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId }).Entity;
            await db.SaveChangesAsync();

            db.CashTransactions.Add(new CashTransaction
            {
                CurrencyId = 1,
                MethodId = PaymentMethodConsts.BankTransfer,
                AccountId = bankAcc.AccountId,
                TransactionType = TransactionTypes.Capital,
                CashFlowDirection = CashFlowDirections.In,
                IsIncome = true,
                OriginalAmount = 500_000m,
                ExchangeRateUsed = 1m,
                AmountYer = 500_000m,
                ReferenceNumber = $"CAP-{Guid.NewGuid():N}"[..12],
                Notes = "رصيد",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            var supplier = new Supplier { Name = $"مورد تزامن {Guid.NewGuid():N}"[..25], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = 1, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Suppliers.Add(supplier);
            var product = new Product { Name = $"منتج تزامن {Guid.NewGuid():N}"[..25], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 5m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var unit = new ProductUnit { ProductId = product.ProductId, UnitName = "حبة", Barcode = $"PC-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = 1, SalePrice = 200m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, location.LocationId, invType.InvoiceTypeId, supplier.SupplierId, product.ProductId, unit.UnitId, BankId = bankAcc.AccountId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_PURCHASE_INVOICE", "CANCEL_PURCHASE_INVOICE", "CREATE_SUPPLIER_PAYMENT");

        // 1) إرسال نفس طلب الشراء الآجل مرتين في نفس الملي ثانية بنفس IdempotencyKey
        var sharedKey = Guid.NewGuid();
        var payload = new
        {
            IdempotencyKey = sharedKey,
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = (string?)null,
            Notes = "تزامن شراء",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 5m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        };

        var responses = await Task.WhenAll(Client.PostAsJsonAsync("/api/purchases", payload), Client.PostAsJsonAsync("/api/purchases", payload));
        responses.Should().OnlyContain(r => r.IsSuccessStatusCode);

        string no1 = JsonDocument.Parse(await responses[0].Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        string no2 = JsonDocument.Parse(await responses[1].Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        no1.Should().Be(no2);

        int invId = await ExecuteDbContextAsync(async db =>
        {
            (await db.PurchaseInvoices.CountAsync(i => i.IdempotencyKey == sharedKey)).Should().Be(1);
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(5m); // توريد مرة واحدة فقط!
            return (await db.PurchaseInvoices.FirstAsync(i => i.InvoiceNumber == no1)).InvoiceId;
        });

        // 2) تسجيل سند سداد لاحق للمورد على الفاتورة -> ثم محاولة إلغاء الفاتورة يجب أن تُرفض بـ 409 Conflict!
        var payRes = await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/payments", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = (int?)null,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            Notes = "سداد لاحق",
            Payments = new[] { new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankId, Amount = 200m, ReferenceNumber = $"SP-{Guid.NewGuid():N}"[..12] } },
            SpecificInvoiceIdsToPay = new[] { invId }
        });
        payRes.StatusCode.Should().Be(HttpStatusCode.Created, await payRes.Content.ReadAsStringAsync());

        var cancelRes = await Client.PutAsJsonAsync($"/api/purchases/{invId}/cancel", new { Reason = "محاولة إلغاء مع وجود سداد" });
        cancelRes.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // 6. شراء متعدد الوحدات (كرتون 12 + حبة) + بيع كرتون -> منع إلغاء الشراء والمرتجع الزائد (409) -> مرتجع جزئي وإلغائه وفحص إعادة حساب WAC بدقة
    [Fact]
    public async Task PurchaseMultiUnit_SellPart_BlockCancelAndOverReturn_And_VerifyWacReversalOnPartialReturn()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var retReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsPurchaseReturnAllowed);

            // اختيار فئة ضريبية لها سجل ضريبة فعال لتعمل في المبيعات أيضاً
            var taxClass = await db.TaxClasses
                .FirstAsync(t => t.IsActive && db.TaxRateHistories.Any(h => h.TaxClassId == t.TaxClassId && h.IsCurrent && h.IsActive));

            var supplier = new Supplier
            {
                Name = $"مورد متعدد {Guid.NewGuid():N}"[..25],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Suppliers.Add(supplier);

            var product = new Product
            {
                Name = $"منتج كرتون {Guid.NewGuid():N}"[..25],
                CategoryId = category.CategoryId,
                TaxClassId = taxClass.TaxClassId,
                MinStockLevel = 5m,
                IsReturnable = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var pieceUnit = new ProductUnit
            {
                ProductId = product.ProductId,
                UnitName = "حبة",
                Barcode = $"PC1-{Guid.NewGuid():N}"[..16],
                PiecesPerUnit = 1m,
                CurrencyId = CurrencyConsts.YER,
                SalePrice = 800m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            var cartonUnit = new ProductUnit
            {
                ProductId = product.ProductId,
                UnitName = "كرتون",
                Barcode = $"CR12-{Guid.NewGuid():N}"[..16],
                PiecesPerUnit = 12m,
                CurrencyId = CurrencyConsts.YER,
                SalePrice = 9_000m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.ProductUnits.AddRange(pieceUnit, cartonUnit);
            await db.SaveChangesAsync();

            // مخزون قديم: 10 حبات بتكلفة 500 للحبة + سجل تكلفة للكرتون لتمرير فحص المبيعات
            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = product.ProductId,
                Quantity = 10m,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });
            db.ProductPriceHistories.AddRange(
                new ProductPriceHistory { UnitId = pieceUnit.UnitId, EffectivePrice = 800m, EffectiveCost = 500m, ChangeDate = DateTime.UtcNow.AddDays(-5), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new ProductPriceHistory { UnitId = cartonUnit.UnitId, EffectivePrice = 9_000m, EffectiveCost = 6_000m, ChangeDate = DateTime.UtcNow.AddDays(-5), IsCurrent = true, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية بيع بعد الشراء",
                StartDate = DateTime.UtcNow.AddHours(-1),
                OpenedByUserId = user.UserId,
                OpeningCashYer = 10_000m,
                IsClosed = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Periods.Add(period);
            await db.SaveChangesAsync();

            return new
            {
                user.UserId,
                user.Username,
                register.LocationId,
                period.PeriodId,
                invType.InvoiceTypeId,
                supplier.SupplierId,
                product.ProductId,
                PieceUnitId = pieceUnit.UnitId,
                CartonUnitId = cartonUnit.UnitId,
                retReason.ReasonTypeId
            };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_PURCHASE_INVOICE", "CANCEL_PURCHASE_INVOICE", "CREATE_PURCHASE_RETURN", "CANCEL_PURCHASE_RETURN", "CREATE_ORDER");

        // 1) شراء 2 كرتون (24 حبة) بـ 7,200 + 6 حبات بـ 700 -> المضاف 30 حبة بتكلفة 18,600
        // WAC المتوقع: ((10 × 500) + 18,600) / (10 + 30) = 23,600 / 40 = 590.0000
        var purRes = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = (string?)null,
            Notes = "شراء كرتون وحبة",
            Items = new[]
            {
                new { UnitId = seed.CartonUnitId, Quantity = 2m, BonusQuantity = 0m, UnitPrice = 7_200m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null },
                new { UnitId = seed.PieceUnitId, Quantity = 6m, BonusQuantity = 0m, UnitPrice = 700m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null }
            },
            Payments = (object?)null
        });
        purRes.StatusCode.Should().Be(HttpStatusCode.Created, await purRes.Content.ReadAsStringAsync());
        string purNo = JsonDocument.Parse(await purRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var invInfo = await ExecuteDbContextAsync(async db =>
        {
            var inv = await db.PurchaseInvoices.Include(i => i.PurchaseInvoiceDetails).FirstAsync(i => i.InvoiceNumber == purNo);
            (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId)).Quantity.Should().Be(40m);
            (await db.ProductPriceHistories.SingleAsync(p => p.UnitId == seed.PieceUnitId && p.IsCurrent && p.IsActive)).EffectiveCost.Should().Be(590m);

            var pieceDetail = inv.PurchaseInvoiceDetails.First(d => d.UnitId == seed.PieceUnitId);
            var cartonDetail = inv.PurchaseInvoiceDetails.First(d => d.UnitId == seed.CartonUnitId);
            return new { inv.InvoiceId, PieceDetailId = pieceDetail.DetailId, CartonDetailId = cartonDetail.DetailId };
        });

        // 2) بيع 1 كرتون (12 حبة) من نفس المنتج -> يتبقى في المخزون 28 حبة
        var saleRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "بيع جزء من الشحنة",
            Details = new[] { new { UnitId = seed.CartonUnitId, Quantity = 1m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = 1, CurrencyId = 1, Amount = 100_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        saleRes.IsSuccessStatusCode.Should().BeTrue(await saleRes.Content.ReadAsStringAsync());

        // 3) محاولة إلغاء فاتورة الشراء (تحتاج سحب 30، المتاح 28) -> مرفوضة 409 Conflict!
        (await Client.PutAsJsonAsync($"/api/purchases/{invInfo.InvoiceId}/cancel", new { Reason = "مرفوض" })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 4) محاولة إرجاع كل الكمية المشتراة (30 حبة > المتاح 28) -> مرفوضة 409 Conflict!
        var overReturnRes = await Client.PostAsJsonAsync("/api/purchases/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PurchaseInvoiceId = invInfo.InvoiceId,
            LocationId = seed.LocationId,
            PeriodId = (int?)null,
            CashRefundAccountId = (int?)null,
            CashRefundMethodId = (int?)null,
            CashRefundReferenceNumber = (string?)null,
            Notes = "مرتجع زائد",
            Items = new[]
            {
                new { DetailId = invInfo.CartonDetailId, ReasonTypeId = seed.ReasonTypeId, QuantityReturned = 2m },
                new { DetailId = invInfo.PieceDetailId, ReasonTypeId = seed.ReasonTypeId, QuantityReturned = 6m }
            }
        });
        overReturnRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 5) إرجاع 6 حبات فقط (قيمة 4,200): المتبقي 22 حبة -> WAC الجديد = ((28 × 590) - 4,200) / 22 = 12,320 / 22 = 560.0000
        var validRetRes = await Client.PostAsJsonAsync("/api/purchases/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PurchaseInvoiceId = invInfo.InvoiceId,
            LocationId = seed.LocationId,
            PeriodId = (int?)null,
            CashRefundAccountId = (int?)null,
            CashRefundMethodId = (int?)null,
            CashRefundReferenceNumber = (string?)null,
            Notes = "مرتجع 6 حبات",
            Items = new[] { new { DetailId = invInfo.PieceDetailId, ReasonTypeId = seed.ReasonTypeId, QuantityReturned = 6m } }
        });
        validRetRes.StatusCode.Should().Be(HttpStatusCode.Created, await validRetRes.Content.ReadAsStringAsync());
        string retNo = JsonDocument.Parse(await validRetRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        int retId = await ExecuteDbContextAsync(async db =>
        {
            (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId)).Quantity.Should().Be(22m);
            (await db.ProductPriceHistories.SingleAsync(p => p.UnitId == seed.PieceUnitId && p.IsCurrent && p.IsActive)).EffectiveCost.Should().Be(560m);
            return (await db.PurchaseReturns.FirstAsync(r => r.ReturnNumber == retNo)).PurchaseReturnId;
        });

        // 6) إلغاء المرتجع -> يعود المخزون 28 ويعود WAC = ((22 × 560) + 4,200) / 28 = 590.0000
        var cancelRetRes = await Client.PutAsJsonAsync($"/api/purchases/returns/{retId}/cancel", new { Reason = "عكس المرتجع" });
        cancelRetRes.StatusCode.Should().Be(HttpStatusCode.OK, await cancelRetRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            (await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId)).Quantity.Should().Be(28m);
            (await db.ProductPriceHistories.SingleAsync(p => p.UnitId == seed.PieceUnitId && p.IsCurrent && p.IsActive)).EffectiveCost.Should().Be(590m);
        });
    }

    // 7. سداد مورد من درج الكاشير (لفاتورة محددة) + مرتجع مشتريات يسترد فرقاً نقدياً للدرج -> إغلاق الوردية ومطابقة الجرد -> منع إلغاء المرتجع (409)
    [Fact]
    public async Task SupplierPayment_And_PurchaseReturnRefund_InMainCashDrawer_ShouldSyncPeriodCloseAndBlockCancelAfterClose()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);
            var retReason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsPurchaseReturnAllowed);

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية الدرج والمورد",
                StartDate = DateTime.UtcNow.AddHours(-1),
                OpenedByUserId = user.UserId,
                OpeningCashYer = 50_000m,
                IsClosed = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Periods.Add(period);
            await db.SaveChangesAsync();

            // تمويل الدرج بـ 100,000 يمني ليصبح المتوقع المبدئي = 150,000
            db.CashTransactions.Add(new CashTransaction
            {
                PeriodId = period.PeriodId,
                CurrencyId = CurrencyConsts.YER,
                MethodId = PaymentMethodConsts.Cash,
                AccountId = SystemAccountConsts.MainCashAccountId,
                TransactionType = TransactionTypes.Capital,
                CashFlowDirection = CashFlowDirections.In,
                IsIncome = true,
                OriginalAmount = 100_000m,
                ExchangeRateUsed = 1m,
                AmountYer = 100_000m,
                Notes = "تمويل درج",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            var supplier = new Supplier
            {
                Name = $"مورد الدرج {Guid.NewGuid():N}"[..25],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Suppliers.Add(supplier);

            var product = new Product
            {
                Name = $"منتج درج {Guid.NewGuid():N}"[..25],
                CategoryId = category.CategoryId,
                TaxClassId = taxClass.TaxClassId,
                MinStockLevel = 5m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var unit = new ProductUnit
            {
                ProductId = product.ProductId,
                UnitName = "حبة",
                Barcode = $"DR-{Guid.NewGuid():N}"[..16],
                PiecesPerUnit = 1m,
                CurrencyId = CurrencyConsts.YER,
                SalePrice = 200m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            return new
            {
                user.UserId,
                user.Username,
                register.LocationId,
                period.PeriodId,
                invType.InvoiceTypeId,
                supplier.SupplierId,
                unit.UnitId,
                retReason.ReasonTypeId
            };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_PURCHASE_INVOICE", "CREATE_SUPPLIER_PAYMENT", "CREATE_PURCHASE_RETURN", "CANCEL_PURCHASE_RETURN", "CLOSE_PERIOD");

        // 1) إنشاء فاتورتي شراء آجلتين: الأولى 500، الثانية 800
        var p1 = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = (string?)null,
            Notes = "آجل 1",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 5m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        string invNo1 = JsonDocument.Parse(await p1.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var p2 = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = (string?)null,
            Notes = "آجل 2",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 8m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        string invNo2 = JsonDocument.Parse(await p2.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var invIds = await ExecuteDbContextAsync(async db =>
        {
            var inv1 = await db.PurchaseInvoices.FirstAsync(i => i.InvoiceNumber == invNo1);
            var inv2 = await db.PurchaseInvoices.Include(i => i.PurchaseInvoiceDetails).FirstAsync(i => i.InvoiceNumber == invNo2);
            return new { Inv1Id = inv1.InvoiceId, Inv2Id = inv2.InvoiceId, Inv2DetailId = inv2.PurchaseInvoiceDetails.First().DetailId };
        });

        // 2) سداد 500 ريال من درج الكاشير لفاتورة 2 تحديداً (SpecificInvoiceIdsToPay) -> يتبقى عليها 300 وتبقى فاتورة 1 كما هي 500!
        var payRes = await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/payments", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            Notes = "سداد محدد من الدرج",
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, Amount = 500m, ReferenceNumber = (string?)null } },
            SpecificInvoiceIdsToPay = new[] { invIds.Inv2Id }
        });
        payRes.StatusCode.Should().Be(HttpStatusCode.Created, await payRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            (await db.ViewSupplierOutstandingInvoices.SingleAsync(v => v.InvoiceID == invIds.Inv1Id)).RemainingDebtAmount.Should().Be(500m);
            (await db.ViewSupplierOutstandingInvoices.SingleAsync(v => v.InvoiceID == invIds.Inv2Id)).RemainingDebtAmount.Should().Be(300m);
        });

        // 3) مرتجع مشتريات 5 حبات (500 ريال) من فاتورة 2 -> يطفئ الدين (300) ويسترد 200 كاشاً داخل درج الكاشير!
        var retRes = await Client.PostAsJsonAsync("/api/purchases/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PurchaseInvoiceId = invIds.Inv2Id,
            LocationId = seed.LocationId,
            PeriodId = seed.PeriodId,
            CashRefundAccountId = SystemAccountConsts.MainCashAccountId,
            CashRefundMethodId = PaymentMethodConsts.Cash,
            CashRefundReferenceNumber = (string?)null,
            Notes = "استرداد للدرج",
            Items = new[] { new { DetailId = invIds.Inv2DetailId, ReasonTypeId = seed.ReasonTypeId, QuantityReturned = 5m } }
        });
        retRes.StatusCode.Should().Be(HttpStatusCode.Created, await retRes.Content.ReadAsStringAsync());
        string retNo = JsonDocument.Parse(await retRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        int retId = await ExecuteDbContextAsync(async db => (await db.PurchaseReturns.FirstAsync(r => r.ReturnNumber == retNo)).PurchaseReturnId);

        // 4) إغلاق الوردية: المتوقع = 50,000 + 100,000 - 500 (صرف مورد) + 200 (استرداد مرتجع) = 149,700
        var closeRes = await Client.PostAsJsonAsync($"/api/periods/{seed.PeriodId}/close", new
        {
            ActualCashYER = 149_700m,
            ClosingNotes = "جرد مطابق مع سداد ومرتجع المورد"
        });
        var closeBody = await closeRes.Content.ReadAsStringAsync();
        closeRes.StatusCode.Should().Be(HttpStatusCode.OK, closeBody);
        var closeData = JsonDocument.Parse(closeBody).RootElement.GetProperty("data");
        closeData.GetProperty("expectedCashYER").GetDecimal().Should().Be(149_700m);
        closeData.GetProperty("differenceYER").GetDecimal().Should().Be(0m);

        // 5) منع إلغاء مرتجع المشتريات بعد إغلاق الوردية (409 Conflict)
        var cancelAfterClose = await Client.PutAsJsonAsync($"/api/purchases/returns/{retId}/cancel", new { Reason = "بعد الإغلاق" });
        cancelAfterClose.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // 8. سند سداد مورد مستقل بالطرق الثلاث معاً (كاش من الدرج + تحويل بنكي + بطاقة شبكة) -> 3 حركات صرف وتأثير الكاش فقط على جرد الوردية
    [Fact]
    public async Task SupplierPayment_WithThreePaymentMethodsCombined_ShouldRecordAllThreeAndDeductOnlyCashFromDrawer()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var invType = await db.PurchaseInvoiceTypes.FirstAsync(t => t.IsActive);
            var taxClass = await db.TaxClasses.FirstAsync(t => t.IsActive);
            var category = await db.Categories.FirstAsync(c => c.IsActive);

            var bankAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Bank)
                ?? db.FinancialAccounts.Add(new FinancialAccount { AccountName = "بنك ثلاثي", AccountTypeId = AccountTypeConsts.Bank, BaseCurrencyId = 1, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId }).Entity;
            var cardAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Credit)
                ?? db.FinancialAccounts.Add(new FinancialAccount { AccountName = "شبكة ثلاثي", AccountTypeId = AccountTypeConsts.Credit, BaseCurrencyId = 1, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId }).Entity;
            await db.SaveChangesAsync();

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية سداد مورد ثلاثي",
                StartDate = DateTime.UtcNow.AddHours(-1),
                OpenedByUserId = user.UserId,
                OpeningCashYer = 20_000m,
                IsClosed = false,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Periods.Add(period);
            await db.SaveChangesAsync();

            // تمويل الدرج والبنك والشبكة
            db.CashTransactions.AddRange(
                new CashTransaction { PeriodId = period.PeriodId, CurrencyId = 1, MethodId = PaymentMethodConsts.Cash, AccountId = 1, TransactionType = TransactionTypes.Capital, CashFlowDirection = CashFlowDirections.In, IsIncome = true, OriginalAmount = 50_000m, ExchangeRateUsed = 1m, AmountYer = 50_000m, Notes = "تمويل درج", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new CashTransaction { CurrencyId = 1, MethodId = PaymentMethodConsts.BankTransfer, AccountId = bankAcc.AccountId, TransactionType = TransactionTypes.Capital, CashFlowDirection = CashFlowDirections.In, IsIncome = true, OriginalAmount = 50_000m, ExchangeRateUsed = 1m, AmountYer = 50_000m, ReferenceNumber = $"B3-{Guid.NewGuid():N}"[..12], Notes = "تمويل بنك", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId },
                new CashTransaction { CurrencyId = 1, MethodId = PaymentMethodConsts.CreditCard, AccountId = cardAcc.AccountId, TransactionType = TransactionTypes.Capital, CashFlowDirection = CashFlowDirections.In, IsIncome = true, OriginalAmount = 50_000m, ExchangeRateUsed = 1m, AmountYer = 50_000m, ReferenceNumber = $"C3-{Guid.NewGuid():N}"[..12], Notes = "تمويل شبكة", IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId });

            var supplier = new Supplier { Name = $"مورد ثلاثي {Guid.NewGuid():N}"[..25], Phone = $"77{Random.Shared.Next(1000000, 9999999)}", DefaultCurrencyId = 1, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Suppliers.Add(supplier);
            var product = new Product { Name = $"منتج ثلاثي {Guid.NewGuid():N}"[..25], CategoryId = category.CategoryId, TaxClassId = taxClass.TaxClassId, MinStockLevel = 5m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            var unit = new ProductUnit { ProductId = product.ProductId, UnitName = "حبة", Barcode = $"S3-{Guid.NewGuid():N}"[..16], PiecesPerUnit = 1m, CurrencyId = 1, SalePrice = 200m, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = user.UserId, LastModified = DateTime.UtcNow, UserModified = user.UserId };
            db.ProductUnits.Add(unit);
            await db.SaveChangesAsync();

            return new { user.UserId, user.Username, register.LocationId, period.PeriodId, invType.InvoiceTypeId, supplier.SupplierId, unit.UnitId, BankId = bankAcc.AccountId, CardId = cardAcc.AccountId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_PURCHASE_INVOICE", "CREATE_SUPPLIER_PAYMENT", "CLOSE_PERIOD");

        // 1) إنشاء فاتورة شراء آجلة بقيمة 10,000 ريال
        var pRes = await Client.PostAsJsonAsync("/api/purchases", new
        {
            IdempotencyKey = Guid.NewGuid(),
            InvoiceTypeId = seed.InvoiceTypeId,
            SupplierId = seed.SupplierId,
            LocationId = seed.LocationId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            PeriodId = (int?)null,
            SupplierInvoiceNo = (string?)null,
            Notes = "آجل ثلاثي",
            Items = new[] { new { UnitId = seed.UnitId, Quantity = 100m, BonusQuantity = 0m, UnitPrice = 100m, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null } },
            Payments = (object?)null
        });
        pRes.StatusCode.Should().Be(HttpStatusCode.Created, await pRes.Content.ReadAsStringAsync());
        string invNo = JsonDocument.Parse(await pRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        int invId = await ExecuteDbContextAsync(async db => (await db.PurchaseInvoices.FirstAsync(i => i.InvoiceNumber == invNo)).InvoiceId);

        // 2) سداد جزئي (8,000 من 10,000) بالطرق الثلاث معاً: 2,000 كاش من الدرج + 5,000 بنك + 1,000 شبكة -> المتبقي 2,000 (Partial)
        var payRes = await Client.PostAsJsonAsync($"/api/suppliers/{seed.SupplierId}/payments", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CurrencyId = CurrencyConsts.YER,
            ExchangeRate = 1m,
            Notes = "سداد ثلاثي مختلط",
            Payments = new object[]
            {
                new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, Amount = 2_000m, ReferenceNumber = (string?)null },
                new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankId, Amount = 5_000m, ReferenceNumber = $"SPB-{Guid.NewGuid():N}"[..12] },
                new { MethodId = PaymentMethodConsts.CreditCard, AccountId = seed.CardId, Amount = 1_000m, ReferenceNumber = $"SPC-{Guid.NewGuid():N}"[..12] }
            },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        });
        var payBody = await payRes.Content.ReadAsStringAsync();
        payRes.StatusCode.Should().Be(HttpStatusCode.Created, $"فشل السداد الثلاثي: {payBody}");
        int batchId = JsonDocument.Parse(payBody).RootElement.GetProperty("data").GetProperty("paymentBatchId").GetInt32();

        await ExecuteDbContextAsync(async db =>
        {
            // تسجيل 3 حركات صرف في 3 حسابات مختلفة + بقاء الفاتورة Partial بدين 2,000
            var txs = await db.CashTransactions.Where(c => c.PaymentBatchId == batchId && c.IsActive).ToListAsync();
            txs.Should().HaveCount(3);
            txs.Sum(t => t.AmountYer).Should().Be(8_000m);

            (await db.PurchaseInvoices.FirstAsync(i => i.InvoiceId == invId)).PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);
            (await db.ViewSupplierOutstandingInvoices.SingleAsync(v => v.InvoiceID == invId)).RemainingDebtAmount.Should().Be(2_000m);
        });

        // 3) إغلاق الوردية: الدرج (20,000 + 50,000) يُخصم منه 2,000 كاش فقط (وليس 8,000!) -> المتوقع = 68,000
        var closeRes = await Client.PostAsJsonAsync($"/api/periods/{seed.PeriodId}/close", new
        {
            ActualCashYER = 68_000m,
            ClosingNotes = "جرد مطابق بعد سداد ثلاثي"
        });
        closeRes.StatusCode.Should().Be(HttpStatusCode.OK, await closeRes.Content.ReadAsStringAsync());
        var closeData = JsonDocument.Parse(await closeRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        closeData.GetProperty("expectedCashYER").GetDecimal().Should().Be(68_000m);
        closeData.GetProperty("differenceYER").GetDecimal().Should().Be(0m);
    }

}