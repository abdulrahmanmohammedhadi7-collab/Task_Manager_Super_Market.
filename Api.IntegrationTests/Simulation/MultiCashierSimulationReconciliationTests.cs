using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Models;
using Domain.Constants;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace Api.IntegrationTests.Simulation;

[Trait("Category", "Simulation")]
public class MultiCashierSimulationReconciliationTests : IntegrationTestBase
{
    private const int SimulationSeed = 20261208;
    private readonly ITestOutputHelper _output;

    public MultiCashierSimulationReconciliationTests(
        CustomWebApplicationFactory factory,
        ITestOutputHelper output) : base(factory)
    {
        _output = output;
    }

    // اختبار المحاكاة والمطابقة المحاسبية الشامل:
    // يشغّل يوماً كاملاً مزدحماً بـ 3 كاشيرات ومحاسب وأمين مخزن يعملون بالتوازي (Task.WhenAll) عبر ~140+ عملية متنوعة
    // ثم يفحص المدقق المحاسبي الآلي القوانين الرياضية الـ 7 الصارمة في منتصف اليوم وبعد إغلاق كل الورديات بفارق 0.00 ريال!
    [Fact]
    public async Task FullMultiCashierDaySimulation_ShouldMaintainZero500ErrorsAndPassAll7AccountingInvariants()
    {
        var sw = Stopwatch.StartNew();
        var rng = new Random(SimulationSeed);
        var errors500 = new ConcurrentBag<string>();

        using var world = await SimulationWorld.CreateAsync(Factory);

        int okPurchases = 0, okSales = 0, okReturns = 0, okOrderCancels = 0;
        int okTransfers = 0, okAdjustments = 0, okExpenses = 0, okCashTransfers = 0;
        int okCustReceipts = 0, okSuppPayments = 0, okBatchCancels = 0;

        async Task<HttpResponseMessage> TrackAsync(string opName, Task<HttpResponseMessage> call)
        {
            var res = await call;
            if (res.StatusCode == HttpStatusCode.InternalServerError)
            {
                string body = await res.Content.ReadAsStringAsync();
                errors500.Add($"[500 in {opName}] {body}");
            }
            return res;
        }

        // =========================================================================
        // 🌊 الموجة 1: فتح 3 ورديات بالتوازي + تمويل البنك والخزينة + توريد 10 فواتير مشتريات متزامنة (YER و SAR + بونص)
        // =========================================================================
        var openTasks = world.Cashiers.Select((c, idx) =>
            TrackAsync($"OpenPeriod-C{idx + 1}", c.Client.PostAsJsonAsync("/api/periods/open", new
            {
                RegisterId = c.RegisterId,
                Name = $"وردية محاكاة كاشير {idx + 1}",
                OpeningCashYER = 50_000m
            }))).ToList();

        var fundBankTask = TrackAsync("FundBank", world.AdminClient.PostAsJsonAsync("/api/cashtransactions/capital", new
        {
            AccountId = world.BankAccountId,
            MethodId = PaymentMethodConsts.BankTransfer,
            CurrencyId = CurrencyConsts.YER,
            OriginalAmount = 2_000_000m,
            ExchangeRate = 1m,
            IsDeposit = true,
            PeriodId = (int?)null,
            ReferenceNumber = $"SIM-FB-{Guid.NewGuid():N}"[..16],
            Notes = "تمويل بنك المحاكاة"
        }));

        var fundSarBankTask = TrackAsync("FundSarBank", world.AdminClient.PostAsJsonAsync("/api/cashtransactions/capital", new
        {
            AccountId = world.SarBankAccountId,
            MethodId = PaymentMethodConsts.BankTransfer,
            CurrencyId = CurrencyConsts.SAR,
            OriginalAmount = 100_000m,
            ExchangeRate = 400m,
            IsDeposit = true,
            PeriodId = (int?)null,
            ReferenceNumber = $"SIM-FS-{Guid.NewGuid():N}"[..16],
            Notes = "تمويل بنك سعودي"
        }));

        var fundTreasuryTask = TrackAsync("FundTreasury", world.AdminClient.PostAsJsonAsync("/api/cashtransactions/capital", new
        {
            AccountId = world.TreasuryAccountId,
            MethodId = PaymentMethodConsts.Cash,
            CurrencyId = CurrencyConsts.YER,
            OriginalAmount = 1_000_000m,
            ExchangeRate = 1m,
            IsDeposit = true,
            PeriodId = (int?)null,
            ReferenceNumber = (string?)null,
            Notes = "تمويل خزينة المحاكاة"
        }));

        await Task.WhenAll(openTasks.Cast<Task>().Append(fundBankTask).Append(fundTreasuryTask).Append(fundTreasuryTask));

        var periodIds = new List<int>();
        foreach (var ot in openTasks)
        {
            var r = await ot;
            r.StatusCode.Should().Be(HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
            periodIds.Add(JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32());
        }
        (await fundBankTask).StatusCode.Should().Be(HttpStatusCode.Created);
        (await fundTreasuryTask).StatusCode.Should().Be(HttpStatusCode.Created);
        (await fundSarBankTask).StatusCode.Should().Be(HttpStatusCode.Created);

        // توريد 10 فواتير مشتريات متزامنة (للفرع الرئيسي وللمخزن، باليمني وبالسعودي، مع بونص ودفعات فورية وجزئية وآجلة)
        var purchaseTasks = Enumerable.Range(0, 10).Select(i =>
        {
            bool isSar = i % 3 == 0;
            bool toBranch = i < 6; // أول 6 فواتير للفرع مباشرة لتوفر بضاعة فورية، والبقية للمخزن
            var p1 = world.Products[i % world.Products.Count];
            var p2 = world.Products[(i + 2) % world.Products.Count];

            decimal price1 = isSar ? Math.Round(p1.BaseCost / 400m, 2) : p1.BaseCost;
            decimal price2 = isSar ? Math.Round(p2.BaseCost / 400m, 2) : p2.BaseCost;

            object[]? payments = i % 2 == 0
                ? new object[]
                {
                    new
                    {
                        MethodId = PaymentMethodConsts.BankTransfer,
                        AccountId = isSar ? world.SarBankAccountId : world.BankAccountId,
                        Amount = isSar ? 10m : 5_000m,
                        ReferenceNumber = $"SIM-PUR-{i}-{Guid.NewGuid():N}"[..18]
                    }
                }
                : null;

            return TrackAsync($"Purchase-{i}", world.AdminClient.PostAsJsonAsync("/api/purchases", new
            {
                IdempotencyKey = Guid.NewGuid(),
                InvoiceTypeId = world.PurchaseInvoiceTypeId,
                SupplierId = isSar ? world.SarSupplierId : world.YerSupplierId,
                LocationId = toBranch ? world.BranchLocationId : world.WarehouseLocationId,
                PeriodId = (int?)null,
                CurrencyId = isSar ? CurrencyConsts.SAR : CurrencyConsts.YER,
                ExchangeRate = isSar ? 400m : 1m,
                SupplierInvoiceNo = $"SUP-SIM-{i + 1}",
                Notes = $"توريد محاكاة #{i + 1}",
                Items = new[]
                {
                    new { UnitId = p1.UnitId, Quantity = 30m, BonusQuantity = 2m, UnitPrice = price1, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)DateOnly.FromDateTime(DateTime.UtcNow.AddDays(45 + i)) },
                    new { UnitId = p2.UnitId, Quantity = 25m, BonusQuantity = 0m, UnitPrice = price2, DiscountAmount = 0m, TaxPercentage = 0m, ExpiryDate = (DateOnly?)null }
                },
                Payments = payments
            }));
        }).ToList();

        var purchaseResponses = await Task.WhenAll(purchaseTasks);
        okPurchases = purchaseResponses.Count(r => r.StatusCode == HttpStatusCode.Created);

        // =========================================================================
        // 🌊 الموجة 2: ساعة الذروة! 60 فاتورة بيع من 3 كاشيرات + 8 تحويلات مخزنية + 6 تسويات + 8 مصروفات + 6 تحويلات مالية معاً!
        // =========================================================================
        var wave2Tasks = new List<Task>();

        // أ) 60 فاتورة بيع متزامنة موزّعة على الكاشيرات الثلاثة (كاش+باقي، مختلط، آجل على العملاء الثلاثة)
        var createdOrderReceipts = new ConcurrentBag<(int CashierIdx, string ReceiptNo)>();
        for (int i = 0; i < 60; i++)
        {
            int idx = i;
            int cashierIdx = idx % 3;
            var cashier = world.Cashiers[cashierIdx];
            int periodId = periodIds[cashierIdx];

            int pIdx1 = rng.Next(world.Products.Count);
            int pIdx2 = (pIdx1 + 1 + rng.Next(world.Products.Count - 1)) % world.Products.Count;
            var prod1 = world.Products[pIdx1];
            var prod2 = world.Products[pIdx2];
            decimal q1 = rng.Next(1, 4);
            decimal q2 = rng.Next(1, 3);

            int mode = idx % 5; // 0,1 = كاش+باقي | 2 = مختلط | 3 = آجل لسقف مفتوح | 4 = آجل لسقف ضيق (يختبر CreditLimit!)
            int? customerId = mode switch
            {
                3 => world.CustomerIds[1 + (idx % 2)],
                4 => world.TightCreditCustomerId,
                _ => null
            };

            object[]? payments = mode switch
            {
                0 or 1 => new object[]
                {
                    new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 50_000m, ReferenceNumber = (string?)null, Notes = (string?)null }
                },
                2 => new object[]
                {
                    new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = world.BankAccountId, CurrencyId = CurrencyConsts.YER, Amount = 500m, ReferenceNumber = $"SIM-MB-{idx}-{Guid.NewGuid():N}"[..18], Notes = (string?)null },
                    new { MethodId = PaymentMethodConsts.CreditCard, AccountId = world.CardAccountId, CurrencyId = CurrencyConsts.YER, Amount = 500m, ReferenceNumber = $"SIM-MC-{idx}-{Guid.NewGuid():N}"[..18], Notes = (string?)null },
                    new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 50_000m, ReferenceNumber = (string?)null, Notes = (string?)null }
                },
                _ => null
            };

            wave2Tasks.Add(Task.Run(async () =>
            {
                var res = await TrackAsync($"Sale-{idx}", cashier.Client.PostAsJsonAsync("/api/orders", new
                {
                    IdempotencyKey = Guid.NewGuid(),
                    PeriodId = periodId,
                    CustomerId = customerId,
                    Notes = $"بيع محاكاة #{idx + 1}",
                    Details = new[]
                    {
                        new { UnitId = prod1.UnitId, Quantity = q1 },
                        new { UnitId = prod2.UnitId, Quantity = q2 }
                    },
                    Payments = payments
                }));

                if (res.IsSuccessStatusCode)
                {
                    Interlocked.Increment(ref okSales);
                    string rec = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
                    createdOrderReceipts.Add((cashierIdx, rec));
                }
            }));
        }

        // ب) 8 تحويلات مخزنية متزامنة (المخزن <-> الفرع)
        for (int i = 0; i < 8; i++)
        {
            int idx = i;
            bool whToBranch = idx % 2 == 0;
            var prod = world.Products[idx % world.Products.Count];

            wave2Tasks.Add(Task.Run(async () =>
            {
                var res = await TrackAsync($"Transfer-{idx}", world.AdminClient.PostAsJsonAsync("/api/transferorders", new
                {
                    IdempotencyKey = Guid.NewGuid(),
                    FromLocationId = whToBranch ? world.WarehouseLocationId : world.BranchLocationId,
                    ToLocationId = whToBranch ? world.BranchLocationId : world.WarehouseLocationId,
                    Notes = $"تحويل محاكاة #{idx + 1}",
                    Items = new[] { new { UnitId = prod.UnitId, Quantity = 3m } }
                }));
                if (res.StatusCode == HttpStatusCode.Created) Interlocked.Increment(ref okTransfers);
            }));
        }

        // ج) 6 تسويات جردية متزامنة (موجبة وسالبة)
        for (int i = 0; i < 6; i++)
        {
            int idx = i;
            var prod = world.Products[idx % world.Products.Count];
            decimal delta = idx % 2 == 0 ? 2m : -1m;

            wave2Tasks.Add(Task.Run(async () =>
            {
                var res = await TrackAsync($"Adjust-{idx}", world.AdminClient.PostAsJsonAsync("/api/inventory/adjust", new
                {
                    LocationId = world.BranchLocationId,
                    UnitId = prod.UnitId,
                    QuantityChange = delta,
                    ReasonTypeId = world.AdjustmentReasonId,
                    Notes = $"تسوية محاكاة #{idx + 1}"
                }));
                if (res.StatusCode == HttpStatusCode.OK) Interlocked.Increment(ref okAdjustments);
            }));
        }

        // د) 8 مصروفات تشغيلية متزامنة (من الخزينة والبنك)
        for (int i = 0; i < 8; i++)
        {
            int idx = i;
            bool fromBank = idx % 2 == 0;
            wave2Tasks.Add(Task.Run(async () =>
            {
                var res = await TrackAsync($"Expense-{idx}", world.AdminClient.PostAsJsonAsync("/api/cashtransactions/expenses", new
                {
                    ExpenseCategoryId = world.ExpenseCategoryId,
                    AccountId = fromBank ? world.BankAccountId : world.TreasuryAccountId,
                    MethodId = fromBank ? PaymentMethodConsts.BankTransfer : PaymentMethodConsts.Cash,
                    CurrencyId = CurrencyConsts.YER,
                    OriginalAmount = 2_500m,
                    ExchangeRate = 1m,
                    PeriodId = (int?)null,
                    ReferenceNumber = fromBank ? $"SIM-EX-{idx}-{Guid.NewGuid():N}"[..18] : (string?)null,
                    Notes = $"مصروف محاكاة #{idx + 1}"
                }));
                if (res.StatusCode == HttpStatusCode.Created) Interlocked.Increment(ref okExpenses);
            }));
        }

        // هـ) 6 تحويلات مالية متعاكسة متزامنة بين البنك والخزينة
        for (int i = 0; i < 6; i++)
        {
            int idx = i;
            bool bankToTreas = idx % 2 == 0;
            wave2Tasks.Add(Task.Run(async () =>
            {
                var res = await TrackAsync($"CashTransfer-{idx}", world.AdminClient.PostAsJsonAsync("/api/cashtransactions/transfers", new
                {
                    FromAccountId = bankToTreas ? world.BankAccountId : world.TreasuryAccountId,
                    ToAccountId = bankToTreas ? world.TreasuryAccountId : world.BankAccountId,
                    MethodId = bankToTreas ? PaymentMethodConsts.BankTransfer : PaymentMethodConsts.Cash,
                    CurrencyId = CurrencyConsts.YER,
                    OriginalAmount = 15_000m,
                    ExchangeRate = 1m,
                    PeriodId = (int?)null,
                    ReferenceNumber = bankToTreas ? $"SIM-CT-{idx}-{Guid.NewGuid():N}"[..18] : (string?)null,
                    Notes = $"تحويل مالي محاكاة #{idx + 1}"
                }));
                if (res.StatusCode == HttpStatusCode.Created) Interlocked.Increment(ref okCashTransfers);
            }));
        }

        await Task.WhenAll(wave2Tasks);

        // 🔍 تدقيق منتصف اليوم (الورديات مفتوحة بعد العاصفة!)
        await AccountingAuditor.VerifyAllInvariantsAsync(Factory, world, "Mid-Day", checkClosedPeriodsAndReports: false);

        // =========================================================================
        // 🌊 الموجة 3: مرتجعات مبيعات (سليم + تالف) + إلغاءات + سندات قبض وسداد FIFO متزامنة
        // =========================================================================
        var sampleOrders = await ExecuteDbContextAsync(async db =>
            await db.Orders
                .Include(o => o.OrderDetails)
                .Where(o => o.IsActive)
                .OrderBy(o => o.OrderId)
                .Take(16)
                .Select(o => new
                {
                    o.OrderId,
                    o.PeriodId,
                    FirstDetailId = o.OrderDetails.First().OrderDetailId,
                    FirstQty = o.OrderDetails.First().Quantity
                })
                .ToListAsync());

        var wave3Tasks = new List<Task>();

        // أ) 10 مرتجعات مبيعات (نصفها يحتوي على تالف لا يعود للمخزون!)
        for (int i = 0; i < Math.Min(10, sampleOrders.Count); i++)
        {
            int idx = i;
            var ord = sampleOrders[idx];
            int cashierIdx = periodIds.IndexOf(ord.PeriodId);
            var cashier = world.Cashiers[cashierIdx >= 0 ? cashierIdx : 0];
            decimal qtyRet = Math.Min(1m, ord.FirstQty);
            decimal damaged = idx % 2 == 0 ? qtyRet : 0m; // نصف المرتجعات تالف بالكامل ونصفها سليم!

            wave3Tasks.Add(Task.Run(async () =>
            {
                var res = await TrackAsync($"OrderReturn-{idx}", cashier.Client.PostAsJsonAsync($"/api/orders/{ord.OrderId}/returns", new
                {
                    IdempotencyKey = Guid.NewGuid(),
                    PeriodId = ord.PeriodId,
                    Notes = $"مرتجع محاكاة #{idx + 1}",
                    Items = new[] { new { OrderDetailId = ord.FirstDetailId, QuantityReturned = qtyRet, DamagedQuantity = damaged, ReasonTypeId = world.SalesReturnReasonId } }
                }));
                if (res.StatusCode == HttpStatusCode.Created) Interlocked.Increment(ref okReturns);
            }));
        }

        // ب) إلغاء 4 فواتير مبيعات أخرى
        for (int i = 10; i < Math.Min(14, sampleOrders.Count); i++)
        {
            int idx = i;
            var ord = sampleOrders[idx];
            wave3Tasks.Add(Task.Run(async () =>
            {
                var res = await TrackAsync($"CancelOrder-{idx}", world.AdminClient.PutAsJsonAsync($"/api/orders/{ord.OrderId}/cancel", new { Reason = $"إلغاء محاكاة #{idx}" }));
                if (res.StatusCode == HttpStatusCode.OK) Interlocked.Increment(ref okOrderCancels);
            }));
        }

        // ج) 6 سندات قبض عملاء FIFO متزامنة (تختبر قفل العميل والوردية معاً!)
        var createdReceiptBatchIds = new ConcurrentBag<int>();
        for (int i = 0; i < 6; i++)
        {
            int idx = i;
            int custId = world.CustomerIds[idx % world.CustomerIds.Count];
            int cashierIdx = idx % 3;
            var cashier = world.Cashiers[cashierIdx];
            int periodId = periodIds[cashierIdx];

            wave3Tasks.Add(Task.Run(async () =>
            {
                var res = await TrackAsync($"CustReceipt-{idx}", cashier.Client.PostAsJsonAsync($"/api/customers/{custId}/receipts", new
                {
                    IdempotencyKey = Guid.NewGuid(),
                    PeriodId = periodId,
                    Notes = $"سند قبض محاكاة #{idx + 1}",
                    Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 1_500m, ReferenceNumber = (string?)null } },
                    SpecificInvoiceIdsToPay = Array.Empty<int>()
                }));
                if (res.StatusCode == HttpStatusCode.OK)
                {
                    Interlocked.Increment(ref okCustReceipts);
                    string code = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
                    if (int.TryParse(code.Replace("REC-", ""), out int bid))
                        createdReceiptBatchIds.Add(bid);
                }
            }));
        }

        // د) 6 سندات سداد موردين FIFO متزامنة (باليمني وبالسعودي من البنك!)
        for (int i = 0; i < 6; i++)
        {
            int idx = i;
            bool isSar = idx % 2 == 1;
            int suppId = isSar ? world.SarSupplierId : world.YerSupplierId;

            wave3Tasks.Add(Task.Run(async () =>
            {
                var res = await TrackAsync($"SuppPayment-{idx}", world.AdminClient.PostAsJsonAsync($"/api/suppliers/{suppId}/payments", new
                {
                    IdempotencyKey = Guid.NewGuid(),
                    PeriodId = (int?)null,
                    CurrencyId = isSar ? CurrencyConsts.SAR : CurrencyConsts.YER,
                    ExchangeRate = isSar ? 400m : 1m,
                    Notes = $"سداد مورد محاكاة #{idx + 1}",
                    Payments = new[]
                    {
                        new
                        {
                            MethodId = PaymentMethodConsts.BankTransfer,
                            AccountId =isSar ? world.SarBankAccountId : world.BankAccountId,
                            Amount = isSar ? 15m : 5_000m,
                            ReferenceNumber = $"SIM-SP-{idx}-{Guid.NewGuid():N}"[..18]
                        }
                    },
                    SpecificInvoiceIdsToPay = Array.Empty<int>()
                }));
                if (res.IsSuccessStatusCode) Interlocked.Increment(ref okSuppPayments);
            }));
        }

        await Task.WhenAll(wave3Tasks);

        // إلغاء سند قبض واحد لاختبار عكس FIFO وتحديث حالات الفواتير قبل إغلاق الورديات
        if (createdReceiptBatchIds.TryTake(out int batchToCancel))
        {
            var cancelBatchRes = await TrackAsync("CancelBatch", world.AdminClient.PutAsJsonAsync($"/api/paymentbatches/{batchToCancel}/cancel", new { Reason = "عكس سند في المحاكاة" }));
            if (cancelBatchRes.StatusCode == HttpStatusCode.OK) okBatchCancels++;
        }

        // =========================================================================
        // 🌊 الموجة 4: إغلاق الورديات الثلاث بالتوازي (مطابق / عجز -500 / زيادة +250)
        // =========================================================================
        decimal[] varianceAdjustments = { 0m, -500m, +250m };
        var closeTasks = new List<Task<HttpResponseMessage>>();

        for (int i = 0; i < 3; i++)
        {
            int pid = periodIds[i];
            decimal variance = varianceAdjustments[i];

            decimal expectedDrawer = await ExecuteDbContextAsync(async db =>
            {
                var p = await db.Periods.AsNoTracking().FirstAsync(x => x.PeriodId == pid);
                var netMov = await db.CashTransactions.AsNoTracking()
                    .Where(ct => ct.PeriodId == pid && ct.AccountId == SystemAccountConsts.MainCashAccountId && ct.IsActive)
                    .SumAsync(ct => (decimal?)(ct.IsIncome ? ct.AmountYer : -ct.AmountYer)) ?? 0m;
                return MoneyCalculator.RoundDecimal(p.OpeningCashYer + netMov);
            });

            closeTasks.Add(TrackAsync($"ClosePeriod-{i + 1}", world.Cashiers[i].Client.PostAsJsonAsync($"/api/periods/{pid}/close", new
            {
                ActualCashYER = Math.Max(0m, expectedDrawer + variance),
                ClosingNotes = $"إغلاق محاكاة كاشير {i + 1} (فرق {variance})"
            })));
        }

        var closeResponses = await Task.WhenAll(closeTasks);
        closeResponses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK, "يجب أن تُغلق الورديات الثلاث بنجاح!");

        // =========================================================================
        // 🛡️ التحقق النهائي: صفر أخطاء 500 + حراس الحد الأدنى + التدقيق المحاسبي الكامل للـ 7 قوانين!
        // =========================================================================
        errors500.Should().BeEmpty($"حدثت أخطاء خادم 500 أثناء المحاكاة (Seed={SimulationSeed}):\n{string.Join("\n", errors500)}");

        okPurchases.Should().BeGreaterThanOrEqualTo(8, "يجب نجاح معظم فواتير التوريد");
        okSales.Should().BeGreaterThanOrEqualTo(35, "يجب نجاح عشرات فواتير البيع المتزامنة من 3 كاشيرات");
        okReturns.Should().BeGreaterThanOrEqualTo(5, "يجب نجاح مرتجعات مبيعات");
        okTransfers.Should().BeGreaterThanOrEqualTo(4, "يجب نجاح تحويلات مخزنية");
        okExpenses.Should().BeGreaterThanOrEqualTo(6, "يجب نجاح مصروفات تشغيلية");
        okSuppPayments.Should().BeGreaterThanOrEqualTo(4, "يجب نجاح سندات سداد موردين بالعملتين");

        await AccountingAuditor.VerifyAllInvariantsAsync(Factory, world, "End-Of-Day", checkClosedPeriodsAndReports: true);

        sw.Stop();
        _output.WriteLine($"✅ Simulation PASSED | Seed={SimulationSeed} | Elapsed={sw.Elapsed.TotalSeconds:F2}s");
        _output.WriteLine($"📦 Purchases={okPurchases} | Transfers={okTransfers} | Adjustments={okAdjustments}");
        _output.WriteLine($"🛒 Sales={okSales} | Returns={okReturns} | OrderCancels={okOrderCancels}");
        _output.WriteLine($"💰 CustReceipts={okCustReceipts} | SuppPayments={okSuppPayments} | BatchCancels={okBatchCancels} | Expenses={okExpenses} | CashTransfers={okCashTransfers}");
        _output.WriteLine("⚖️ All 7 Accounting, Inventory & Reports Invariants verified with 0.00 discrepancy!");
    }
}