using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Api.IntegrationTests.Orders;

public class OrdersIntegrationTests : IntegrationTestBase
{
    public OrdersIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. يفحص أن أي طلب بدون JWT Token يُرفض فوراً بـ 401 Unauthorized (اختبار FallbackPolicy + JwtBearer)
    [Fact]
    public async Task CreateOrder_WithoutAuthToken_ShouldReturn401Unauthorized()
    {
        // Arrange: بدون توكن
        ClearAuth();

        // Act
        var response = await Client.PostAsJsonAsync("/api/orders", new { });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // 2. يفحص أن مستخدماً مسجلاً دخوله لكن بدون صلاحية CREATE_ORDER يُرفض بـ 403 Forbidden (اختبار PermissionAuthorizationHandler)
    [Fact]
    public async Task CreateOrder_WithoutCreateOrderPermission_ShouldReturn403Forbidden()
    {
        // Arrange: توكن حقيقي بصلاحية مختلفة فقط
        AuthenticateAs(userId: 1, username: "viewer", permissions: "VIEW_ORDERS");

        // Act
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = 1,
            CustomerId = (int?)null,
            Notes = "تجربة",
            Details = new[] { new { UnitId = 1, Quantity = 1m } },
            Payments = new[] { new { MethodId = 1, AccountId = 1, CurrencyId = 1, Amount = 100m } }
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // 3. يفحص عمل ValidationBehavior + GlobalExceptionHandler: سلة فارغة ترجع 400 BadRequest بصيغة ProblemDetails JSON
    [Fact]
    public async Task CreateOrder_WithEmptyDetails_ShouldReturn400ValidationProblemDetails()
    {
        // Arrange
        AuthenticateAs(userId: 1, username: "cashier", permissions: "CREATE_ORDER");

        // Act
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = 1,
            CustomerId = (int?)null,
            Notes = "",
            Details = Array.Empty<object>(), // سلة فارغة -> يجب أن يمسكها CreateOrderValidator
            Payments = Array.Empty<object>()
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("errors");
    }

    // 4. الرحلة الكاملة على SQL Server الحقيقي: إنشاء فاتورة كاش -> فحص Sequence + خصم InventoryBalance + تسجيل InventoryLog و CashTransaction + فحص Idempotency + قراءة الفاتورة بـ GET
    [Fact]
    public async Task CreateOrder_FullPosJourney_ShouldPersistOrderDeductStockRecordCashAndEnforceIdempotency()
    {
        // Arrange: قراءة أول مستخدم + جهاز كاشير + وحدة منتج فعالة ومسعّرة من قاعدة الاختبار، وفتح وردية وإضافة رصيد مخزون
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var unit = await db.ProductUnits
                .Include(u => u.Product)
                .FirstAsync(u => u.IsActive && u.Product.IsActive && u.SalePrice > 0);

            // التأكد من وجود سجل تكلفة حالي للوحدة الأساسية أو هذه الوحدة (> 0)
            var hasCost = await db.ProductPriceHistories.AnyAsync(p => p.UnitId == unit.UnitId && p.IsCurrent && p.IsActive && p.EffectiveCost > 0);
            if (!hasCost)
            {
                db.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    UnitId = unit.UnitId,
                    EffectivePrice = unit.SalePrice,
                    EffectiveCost = Math.Max(1m, unit.SalePrice / 2m),
                    ChangeDate = DateTime.UtcNow.AddDays(-1),
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                });
            }

            // فتح وردية صالحة لهذا المستخدم
            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية اختبار Integration",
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

            // إضافة رصيد مخزون 50 حبة في فرع الجهاز
            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = unit.ProductId,
                Quantity = 50m,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, period.PeriodId, register.LocationId, unit.UnitId, unit.ProductId, unit.PiecesPerUnit, unit.SalePrice };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_ORDER", "VIEW_ORDER_DETAILS");

        var idempotencyKey = Guid.NewGuid();
        var requestPayload = new
        {
            IdempotencyKey = idempotencyKey,
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "فاتورة Integration حقيقية",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 2m } },
            Payments = new[]
            {
                new
                {
                    MethodId = PaymentMethodConsts.Cash,
                    AccountId = SystemAccountConsts.MainCashAccountId,
                    CurrencyId = CurrencyConsts.YER,
                    Amount = 1_000_000m, // مبلغ كافٍ لتغطية الفاتورة مع الباقي
                    ReferenceNumber = (string?)null,
                    Notes = "دفع نقدي"
                }
            }
        };

        // Act 1: إنشاء الفاتورة عبر HTTP POST الحقيقي
        var createResponse = await Client.PostAsJsonAsync("/api/orders", requestPayload);
        var createBody = await createResponse.Content.ReadAsStringAsync();

        // Assert 1: نجاح الطلب وتوليد رقم فاتورة من SQL Sequence
        createResponse.IsSuccessStatusCode.Should().BeTrue($"الرد من السيرفر: {createBody}");
        using var jsonDoc = JsonDocument.Parse(createBody);
        string receiptNumber = jsonDoc.RootElement.GetProperty("data").GetString()!;
        receiptNumber.Should().StartWith("INV-");

        // Assert 2: التحقق الفعلي من SQL Server (حفظ الفاتورة + خصم المخزون + سجل المخزون + حركات الصندوق)
        await ExecuteDbContextAsync(async db =>
        {
            var order = await db.Orders.Include(o => o.OrderDetails).FirstOrDefaultAsync(o => o.ReceiptNumber == receiptNumber);
            order.Should().NotBeNull();
            order!.OrderDetails.Should().ContainSingle();

            var balance = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            decimal expectedRemaining = Math.Round(50m - (2m * seed.PiecesPerUnit), 3);
            balance.Quantity.Should().Be(expectedRemaining);

            var invLog = await db.InventoryLogs.FirstOrDefaultAsync(l => l.OrderId == order.OrderId);
            invLog.Should().NotBeNull();
            invLog!.ChangeQuantity.Should().Be(-Math.Round(2m * seed.PiecesPerUnit, 3));

            var cashTxCount = await db.CashTransactions.CountAsync(c => c.OrderId == order.OrderId && c.IsActive);
            cashTxCount.Should().BeGreaterThanOrEqualTo(1);
        });

        // Act 2: إعادة إرسال نفس الطلب بنفس IdempotencyKey (اختبار حماية الضغطة المزدوجة على SQL الحقيقي!)
        var duplicateResponse = await Client.PostAsJsonAsync("/api/orders", requestPayload);
        var duplicateBody = await duplicateResponse.Content.ReadAsStringAsync();

        // Assert 3: يرجع نفس رقم الفاتورة ولا يخصم المخزون مرة ثانية!
        duplicateResponse.IsSuccessStatusCode.Should().BeTrue();
        using var dupDoc = JsonDocument.Parse(duplicateBody);
        dupDoc.RootElement.GetProperty("data").GetString().Should().Be(receiptNumber);

        await ExecuteDbContextAsync(async db =>
        {
            var balance = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            balance.Quantity.Should().Be(Math.Round(50m - (2m * seed.PiecesPerUnit), 3)); // لم يُخصم مرة ثانية!
        });

        // Act 3: اختبار مسار GET /api/orders/{receiptNumber} الحقيقي
        var getResponse = await Client.GetAsync($"/api/orders/{receiptNumber}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 5. دورة الآجل الكاملة: فاتورة آجلة -> فحص SQL Views -> مرتجع جزئي -> إلغاء المرتجع -> إلغاء الفاتورة بالكامل
    [Fact]
    public async Task Orders_CreditSaleReturnAndCancellations_ShouldSyncInventoryAndSqlViewsAccurately()
    {
        // Arrange: تجهيز عميل بائتمان عالٍ، وحدة صالحة (مع ضمان IsReturnable = true)، سبب إرجاع، وردية مفتوحة، ورصيد 50 حبة
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);

            // ✅ التعديل هنا: نبحث عن وحدة قابلة للإرجاع، وإن لم توجد نأخذ أي وحدة نشطة مسعّرة ونفعّل عليها الإرجاع
            var unit = await db.ProductUnits
                .Include(u => u.Product)
                .FirstOrDefaultAsync(u => u.IsActive && u.Product.IsActive && u.Product.IsReturnable && u.SalePrice > 0)
                ?? await db.ProductUnits
                    .Include(u => u.Product)
                    .FirstAsync(u => u.IsActive && u.Product.IsActive && u.SalePrice > 0);

            if (!unit.Product.IsReturnable)
                unit.Product.IsReturnable = true;

            var reason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed);

            if (!await db.ProductPriceHistories.AnyAsync(p => p.UnitId == unit.UnitId && p.IsCurrent && p.IsActive && p.EffectiveCost > 0))
            {
                db.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    UnitId = unit.UnitId,
                    EffectivePrice = unit.SalePrice,
                    EffectiveCost = Math.Max(1m, unit.SalePrice / 2m),
                    ChangeDate = DateTime.UtcNow.AddDays(-1),
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                });
            }

            var customer = new Customer
            {
                Name = $"عميل اختبار {Guid.NewGuid():N}"[..25],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                CreditLimit = 10_000_000m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Customers.Add(customer);

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية اختبار الآجل",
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

            decimal initialStock = Math.Round(50m * unit.PiecesPerUnit, 3);

            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = unit.ProductId,
                Quantity = initialStock, // 👈 يكفي دائماً لـ 50 وحدة أياً كان معامل التحويل!
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });


            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, customer.CustomerId, period.PeriodId, register.LocationId, unit.UnitId, unit.ProductId, unit.PiecesPerUnit, reason.ReasonTypeId, InitialStock = initialStock };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_ORDER", "CANCEL_ORDER", "CREATE_ORDER_RETURN", "CANCEL_ORDER_RETURN", "VIEW_ORDER_RETURN_DETAILS");

        // 1) إنشاء فاتورة آجلة (كمية 3)
        var orderRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = seed.CustomerId,
            Notes = "فاتورة آجلة للاختبار",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 3m } },
            Payments = (object?)null
        });
        var orderBody = await orderRes.Content.ReadAsStringAsync();
        orderRes.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء الفاتورة الآجلة: {orderBody}");
        string receiptNo = JsonDocument.Parse(orderBody).RootElement.GetProperty("data").GetString()!;

        var orderInfo = await ExecuteDbContextAsync(async db =>
        {
            var order = await db.Orders.Include(o => o.OrderDetails).FirstAsync(o => o.ReceiptNumber == receiptNo);
            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().Be(order.TotalAmountYer);
            return new { order.OrderId, order.TotalAmountYer, DetailId = order.OrderDetails.First().OrderDetailId };
        });

        // 2) عمل مرتجع جزئي (كمية 1) على الفاتورة الآجلة -> يخصم من الدين ويعيد المخزون
        var retRes = await Client.PostAsJsonAsync($"/api/orders/{orderInfo.OrderId}/returns", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            Notes = "مرتجع جزئي",
            Items = new[] { new { OrderDetailId = orderInfo.DetailId, QuantityReturned = 1m, DamagedQuantity = 0m, ReasonTypeId = seed.ReasonTypeId } }
        });
        var retBody = await retRes.Content.ReadAsStringAsync();
        retRes.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء المرتجع: {retBody}");
        string returnNo = JsonDocument.Parse(retBody).RootElement.GetProperty("data").GetString()!;
        returnNo.Should().StartWith("RET-");

        // فحص GET للمرتجع + فحص انخفاض الدين في الـ SQL View
        var getRetRes = await Client.GetAsync($"/api/orders/returns/{returnNo}");
        getRetRes.StatusCode.Should().Be(HttpStatusCode.OK);

        int returnId = await ExecuteDbContextAsync(async db =>
        {
            var ret = await db.OrderReturns.FirstAsync(r => r.ReturnNumber == returnNo);
            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().Be(orderInfo.TotalAmountYer - ret.TotalRefundAmount);
            return ret.ReturnId;
        });

        // 3) إلغاء المرتجع -> يعود الدين كاملاً
        var cancelRetRes = await Client.PutAsJsonAsync($"/api/orders/returns/{returnId}/cancel", new { Reason = "تراجع العميل عن الإرجاع" });
        cancelRetRes.IsSuccessStatusCode.Should().BeTrue(await cancelRetRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().Be(orderInfo.TotalAmountYer);
        });

        // 4) إلغاء الفاتورة بالكامل -> يعود الرصيد 50 والدين 0 في SQL View!
        var cancelOrderRes = await Client.PutAsJsonAsync($"/api/orders/{orderInfo.OrderId}/cancel", new { Reason = "إلغاء فاتورة الاختبار" });
        cancelOrderRes.IsSuccessStatusCode.Should().BeTrue(await cancelOrderRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(seed.InitialStock);

            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().Be(0m);
        });
    }

    // 6. اختبار التزامن الحقيقي (Concurrency Race): إرسال طلبين في نفس اللحظة بنفس IdempotencyKey على SQL Server
    [Fact]
    public async Task CreateOrder_WhenTwoIdenticalIdempotencyRequestsArriveConcurrently_ShouldCreateOnlyOneOrder()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var unit = await db.ProductUnits.Include(u => u.Product).FirstAsync(u => u.IsActive && u.Product.IsActive && u.SalePrice > 0);

            if (!await db.ProductPriceHistories.AnyAsync(p => p.UnitId == unit.UnitId && p.IsCurrent && p.IsActive && p.EffectiveCost > 0))
            {
                db.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    UnitId = unit.UnitId,
                    EffectivePrice = unit.SalePrice,
                    EffectiveCost = Math.Max(1m, unit.SalePrice / 2m),
                    ChangeDate = DateTime.UtcNow.AddDays(-1),
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                });
            }

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية التزامن",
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

            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = unit.ProductId,
                Quantity = 50m,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, period.PeriodId, register.LocationId, unit.UnitId, unit.ProductId, unit.PiecesPerUnit };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_ORDER");

        var sharedKey = Guid.NewGuid();
        var payload = new
        {
            IdempotencyKey = sharedKey,
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "اختبار تزامن",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 2m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 1_000_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        };

        // Act: إرسال الطلبين معاً في نفس الجزء من الثانية!
        var responses = await Task.WhenAll(
            Client.PostAsJsonAsync("/api/orders", payload),
            Client.PostAsJsonAsync("/api/orders", payload));

        // Assert: كلاهما ينجح ويرجع نفس رقم الفاتورة، وفاتورة واحدة فقط حُفظت وخُصم المخزون مرة واحدة فقط!
        responses.Should().OnlyContain(r => r.IsSuccessStatusCode);

        string receipt1 = JsonDocument.Parse(await responses[0].Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        string receipt2 = JsonDocument.Parse(await responses[1].Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;
        receipt1.Should().Be(receipt2);

        await ExecuteDbContextAsync(async db =>
        {
            (await db.Orders.CountAsync(o => o.IdempotencyKey == sharedKey)).Should().Be(1);
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(Math.Round(50m - (2m * seed.PiecesPerUnit), 3));
        });
    }

    // 7. رحلة الدفع المختلط (كاش + تحويل بنكي + شبكة) + إغلاق الوردية (التأكد أن البنك والشبكة لا يدخلان في جرد الدرج النقدي)
    [Fact]
    public async Task MixedPayment_CashBankAndCard_ThenClosePeriod_ShouldExcludeBankAndCardFromExpectedDrawerCash()
    {
        // Arrange: تجهيز مستخدم، جهاز كاشير، وحدة منتج، وحسابات (بنك + شبكة) في قاعدة الاختبار
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var unit = await db.ProductUnits
                .Include(u => u.Product)
                .FirstAsync(u => u.IsActive && u.Product.IsActive && u.SalePrice > 0);

            if (!await db.ProductPriceHistories.AnyAsync(p => p.UnitId == unit.UnitId && p.IsCurrent && p.IsActive && p.EffectiveCost > 0))
            {
                db.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    UnitId = unit.UnitId,
                    EffectivePrice = unit.SalePrice,
                    EffectiveCost = Math.Max(1m, unit.SalePrice / 2m),
                    ChangeDate = DateTime.UtcNow.AddDays(-1),
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                });
            }

            // التأكد من وجود حساب بنكي وحساب شبكة/ائتمان فعالين في قاعدة الاختبار
            var bankAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Bank);
            if (bankAcc == null)
            {
                bankAcc = new FinancialAccount
                {
                    AccountName = $"بنك اختبار {Guid.NewGuid():N}"[..20],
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
            }

            var creditAcc = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.IsActive && a.AccountTypeId == AccountTypeConsts.Credit);
            if (creditAcc == null)
            {
                creditAcc = new FinancialAccount
                {
                    AccountName = $"شبكة اختبار {Guid.NewGuid():N}"[..20],
                    AccountTypeId = AccountTypeConsts.Credit,
                    BaseCurrencyId = CurrencyConsts.YER,
                    IsSystem = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                };
                db.FinancialAccounts.Add(creditAcc);
            }

            // نضمن كمية شراء تكفي لأن يكون إجمالي الفاتورة > 500 ريال (حتى يغطي التحويل 100 + الشبكة 100 + الكاش الباقي)
            decimal qtyToBuy = Math.Max(2m, Math.Ceiling(1_000m / unit.SalePrice));
            decimal initialStock = Math.Round((qtyToBuy + 10m) * unit.PiecesPerUnit, 3);

            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = unit.ProductId,
                Quantity = initialStock,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, register.RegisterId, unit.UnitId, QtyToBuy = qtyToBuy, BankAccountId = bankAcc.AccountId, CreditAccountId = creditAcc.AccountId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "OPEN_PERIOD", "CLOSE_PERIOD", "CREATE_ORDER");

        // 1) فتح وردية جديدة عبر API الفعلي (رصيد افتتاحي 10,000)
        decimal openingCash = 10_000m;
        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new
        {
            RegisterId = seed.RegisterId,
            Name = "وردية الدفع المختلط",
            OpeningCashYER = openingCash
        });
        var openBody = await openRes.Content.ReadAsStringAsync();
        openRes.StatusCode.Should().Be(HttpStatusCode.Created, $"فشل فتح الوردية: {openBody}");
        int periodId = JsonDocument.Parse(openBody).RootElement.GetProperty("data").GetInt32();

        // 2) إنشاء فاتورة بدفع مختلط (100 تحويل بنكي + 100 بطاقة شبكة + الباقي كاش)
        decimal bankPaid = 100m;
        decimal cardPaid = 100m;
        string bankRef = $"BNK-{Guid.NewGuid():N}"[..16];
        string cardRef = $"CRD-{Guid.NewGuid():N}"[..16];

        var orderRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = periodId,
            CustomerId = (int?)null,
            Notes = "فاتورة دفع مختلط ثلاثي",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = seed.QtyToBuy } },
            Payments = new object[]
            {
                new { MethodId = PaymentMethodConsts.BankTransfer, AccountId = seed.BankAccountId, CurrencyId = CurrencyConsts.YER, Amount = bankPaid, ReferenceNumber = bankRef, Notes = "تحويل" },
                new { MethodId = PaymentMethodConsts.CreditCard, AccountId = seed.CreditAccountId, CurrencyId = CurrencyConsts.YER, Amount = cardPaid, ReferenceNumber = cardRef, Notes = "شبكة" },
                new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 1_000_000m, ReferenceNumber = (string?)null, Notes = "كاش" }
            }
        });
        var orderBody = await orderRes.Content.ReadAsStringAsync();
        orderRes.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء الفاتورة المختلطة: {orderBody}");
        string receiptNo = JsonDocument.Parse(orderBody).RootElement.GetProperty("data").GetString()!;

        decimal orderTotalYER = await ExecuteDbContextAsync(async db =>
        {
            var order = await db.Orders.FirstAsync(o => o.ReceiptNumber == receiptNo);
            order.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);

            // التأكد من تسجيل 4 حركات صندوق: (تحويل IN + شبكة IN + كاش IN + باقي OUT)
            var txs = await db.CashTransactions.Where(c => c.OrderId == order.OrderId && c.IsActive).ToListAsync();
            txs.Should().HaveCount(4);
            return order.TotalAmountYer;
        });

        // 3) إغلاق الوردية: النقد المتوقع بالدرج = الافتتاحي + (إجمالي الفاتورة - البنك - الشبكة)
        decimal expectedDrawerCash = openingCash + (orderTotalYER - bankPaid - cardPaid);

        var closeRes = await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new
        {
            ActualCashYER = expectedDrawerCash,
            ClosingNotes = "جرد مطابق بعد البيع المختلط"
        });
        var closeBody = await closeRes.Content.ReadAsStringAsync();
        closeRes.StatusCode.Should().Be(HttpStatusCode.OK, $"فشل إغلاق الوردية: {closeBody}");

        var closeData = JsonDocument.Parse(closeBody).RootElement.GetProperty("data");
        closeData.GetProperty("expectedCashYER").GetDecimal().Should().Be(expectedDrawerCash);
        closeData.GetProperty("differenceYER").GetDecimal().Should().Be(0m);
        closeData.GetProperty("adjustmentTransactionId").ValueKind.Should().Be(JsonValueKind.Null);

      
    }

    // 8. رحلة الدين الجزئي الكاملة: فاتورة جزئية -> سند قبض يسدد الباقي (Paid) -> منع إلغاء الفاتورة (409) -> إلغاء السند وعودة الفاتورة إلى Partial في SQL Views
    [Fact]
    public async Task PartialOrder_CustomerReceipt_AndCancelPaymentBatch_ShouldUpdateStatusAndSqlViewsCorrectly()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var unit = await db.ProductUnits
                .Include(u => u.Product)
                .FirstAsync(u => u.IsActive && u.Product.IsActive && u.SalePrice > 0);

            if (!await db.ProductPriceHistories.AnyAsync(p => p.UnitId == unit.UnitId && p.IsCurrent && p.IsActive && p.EffectiveCost > 0))
            {
                db.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    UnitId = unit.UnitId,
                    EffectivePrice = unit.SalePrice,
                    EffectiveCost = Math.Max(1m, unit.SalePrice / 2m),
                    ChangeDate = DateTime.UtcNow.AddDays(-1),
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                });
            }

            var customer = new Customer
            {
                Name = $"عميل جزئي {Guid.NewGuid():N}"[..25],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                CreditLimit = 10_000_000m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Customers.Add(customer);

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية الدين الجزئي",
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

            decimal qtyToBuy = Math.Max(2m, Math.Ceiling(1_000m / unit.SalePrice));
            decimal initialStock = Math.Round((qtyToBuy + 10m) * unit.PiecesPerUnit, 3);

            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = unit.ProductId,
                Quantity = initialStock,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, customer.CustomerId, period.PeriodId, unit.UnitId, QtyToBuy = qtyToBuy };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_ORDER", "CANCEL_ORDER", "CREATE_CUSTOMER_RECEIPT", "CANCEL_PAYMENT_BATCH");

        // 1) إنشاء فاتورة بدفع جزئي (100 ريال كاش فقط من إجمالي >= 1000)
        decimal initialPartialPay = 100m;
        var orderRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = seed.CustomerId,
            Notes = "فاتورة دفع جزئي",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = seed.QtyToBuy } },
            Payments = new[]
            {
                new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = initialPartialPay, ReferenceNumber = (string?)null, Notes = "دفعة أولى" }
            }
        });
        var orderBody = await orderRes.Content.ReadAsStringAsync();
        orderRes.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء الفاتورة الجزئية: {orderBody}");
        string receiptNo = JsonDocument.Parse(orderBody).RootElement.GetProperty("data").GetString()!;

        var orderState = await ExecuteDbContextAsync(async db =>
        {
            var order = await db.Orders.FirstAsync(o => o.ReceiptNumber == receiptNo);
            order.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);

            decimal expectedDebt = order.TotalAmountYer - initialPartialPay;
            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().Be(expectedDebt);

            var outView = await db.View_CustomerOutstandingInvoices.FirstAsync(v => v.OrderID == order.OrderId);
            outView.RemainingDebtYER.Should().Be(expectedDebt);

            return new { order.OrderId, ExpectedDebt = expectedDebt };
        });

        // 2) سداد كامل المبلغ المتبقي عبر سند قبض مستقل (CreateCustomerReceipt)
        var receiptRes = await Client.PostAsJsonAsync($"/api/customers/{seed.CustomerId}/receipts", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            Notes = "تصفية باقي الفاتورة",
            Payments = new[]
            {
                new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = orderState.ExpectedDebt, ReferenceNumber = (string?)null }
            },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        });
        var receiptBody = await receiptRes.Content.ReadAsStringAsync();
        receiptRes.StatusCode.Should().Be(HttpStatusCode.OK, $"فشل سند القبض: {receiptBody}");
        string recCode = JsonDocument.Parse(receiptBody).RootElement.GetProperty("data").GetString()!; // REC-{id}
        int batchId = int.Parse(recCode.Replace("REC-", ""));

        await ExecuteDbContextAsync(async db =>
        {
            var order = await db.Orders.FirstAsync(o => o.OrderId == orderState.OrderId);
            order.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);

            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().Be(0m);

            var stillUnpaid = await db.View_CustomerOutstandingInvoices.AnyAsync(v => v.OrderID == orderState.OrderId);
            stillUnpaid.Should().BeFalse();
        });

        // 3) محاولة إلغاء الفاتورة بعد وجود سند قبض لاحق -> يجب أن تُرفض برمز 409 Conflict!
        var cancelOrderAttempt = await Client.PutAsJsonAsync($"/api/orders/{orderState.OrderId}/cancel", new { Reason = "محاولة غير مسموحة" });
        cancelOrderAttempt.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 4) إلغاء سند القبض (CancelPaymentBatch) -> تعود الفاتورة من Paid إلى Partial ويعود الدين في SQL Views!
        var cancelBatchRes = await Client.PutAsJsonAsync($"/api/paymentbatches/{batchId}/cancel", new { Reason = "خطأ في السند" });
        cancelBatchRes.StatusCode.Should().Be(HttpStatusCode.OK, await cancelBatchRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var order = await db.Orders.FirstAsync(o => o.OrderId == orderState.OrderId);
            order.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial);

            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().Be(orderState.ExpectedDebt);

            var outView = await db.View_CustomerOutstandingInvoices.FirstAsync(v => v.OrderID == orderState.OrderId);
            outView.RemainingDebtYER.Should().Be(orderState.ExpectedDebt);
        });
    }

    // 9. دورة الفاتورة المدفوعة كاش + مرتجع بتالف وسليم (التالف لا يعود للمخزن) + Idempotency المرتجع + منع الإلغاء 409 + إلغاء الفاتورة المدفوعة بالكامل
    [Fact]
    public async Task PaidOrder_ReturnWithDamagedQty_Idempotency_BlockCancel_And_CancelPaidOrder_ShouldSyncAllTables()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var unit = await db.ProductUnits
                .Include(u => u.Product)
                .FirstOrDefaultAsync(u => u.IsActive && u.Product.IsActive && u.Product.IsReturnable && u.SalePrice > 0)
                ?? await db.ProductUnits.Include(u => u.Product).FirstAsync(u => u.IsActive && u.Product.IsActive && u.SalePrice > 0);

            if (!unit.Product.IsReturnable)
                unit.Product.IsReturnable = true;

            var reason = await db.InventoryReasons.FirstAsync(r => r.IsActive && r.IsSalesReturnAllowed);

            if (!await db.ProductPriceHistories.AnyAsync(p => p.UnitId == unit.UnitId && p.IsCurrent && p.IsActive && p.EffectiveCost > 0))
            {
                db.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    UnitId = unit.UnitId,
                    EffectivePrice = unit.SalePrice,
                    EffectiveCost = Math.Max(1m, unit.SalePrice / 2m),
                    ChangeDate = DateTime.UtcNow.AddDays(-1),
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                });
            }

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية المرتجع التالف وإلغاء المدفوع",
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

            decimal initialStock = Math.Round(50m * unit.PiecesPerUnit, 3);
            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = unit.ProductId,
                Quantity = initialStock,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, period.PeriodId, register.LocationId, unit.UnitId, unit.ProductId, unit.PiecesPerUnit, reason.ReasonTypeId, InitialStock = initialStock };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_ORDER", "CANCEL_ORDER", "CREATE_ORDER_RETURN", "CANCEL_ORDER_RETURN");

        // 1) إنشاء فاتورة مدفوعة كاش بالكامل (4 وحدات)
        var orderRes = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = (int?)null,
            Notes = "فاتورة مدفوعة كاش",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = 4m } },
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = 1_000_000m, ReferenceNumber = (string?)null, Notes = (string?)null } }
        });
        orderRes.IsSuccessStatusCode.Should().BeTrue(await orderRes.Content.ReadAsStringAsync());
        string receiptNo = JsonDocument.Parse(await orderRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var orderInfo = await ExecuteDbContextAsync(async db =>
        {
            var order = await db.Orders.Include(o => o.OrderDetails).FirstAsync(o => o.ReceiptNumber == receiptNo);
            return new { order.OrderId, DetailId = order.OrderDetails.First().OrderDetailId };
        });

        decimal stockAfterSale = Math.Round(seed.InitialStock - (4m * seed.PiecesPerUnit), 3);

        // 2) مرتجع بوحدتين: 1 سليم + 1 تالف -> يجب أن تعود وحدة واحدة فقط (1 سليم) للمخزن، ويُصرف مبلغ الوحدتين كاشاً من الصندوق
        var returnKey = Guid.NewGuid();
        var returnPayload = new
        {
            IdempotencyKey = returnKey,
            PeriodId = seed.PeriodId,
            Notes = "مرتجع مختلط سليم وتالف",
            Items = new[] { new { OrderDetailId = orderInfo.DetailId, QuantityReturned = 2m, DamagedQuantity = 1m, ReasonTypeId = seed.ReasonTypeId } }
        };

        var retRes = await Client.PostAsJsonAsync($"/api/orders/{orderInfo.OrderId}/returns", returnPayload);
        var retBody = await retRes.Content.ReadAsStringAsync();
        retRes.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء المرتجع: {retBody}");
        string returnNo = JsonDocument.Parse(retBody).RootElement.GetProperty("data").GetString()!;

        // 3) إرسال نفس المرتجع مرة ثانية بنفس IdempotencyKey -> يرجع نفس الرقم دون تكرار الرد النقدي أو المخزون
        var dupRetRes = await Client.PostAsJsonAsync($"/api/orders/{orderInfo.OrderId}/returns", returnPayload);
        dupRetRes.IsSuccessStatusCode.Should().BeTrue();
        JsonDocument.Parse(await dupRetRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString().Should().Be(returnNo);

        int returnId = await ExecuteDbContextAsync(async db =>
        {
            (await db.OrderReturns.CountAsync(r => r.IdempotencyKey == returnKey)).Should().Be(1);

            var ret = await db.OrderReturns.Include(r => r.OrderReturnItems).FirstAsync(r => r.ReturnNumber == returnNo);
            ret.RefundStatusId.Should().Be(PaymentStatusConsts.Paid);
            ret.OrderReturnItems.First().DamagedQuantity.Should().Be(1m);

            // المخزون زاد بوحدة واحدة سليمة فقط (التالف لم يدخل المخزن!)
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(Math.Round(stockAfterSale + (1m * seed.PiecesPerUnit), 3));

            // وجود حركة صرف نقدي (REFUND OUT) واحدة في الصندوق الرئيسي
            var refundTx = await db.CashTransactions.SingleAsync(c => c.OrderReturnId == ret.ReturnId && c.IsActive);
            refundTx.TransactionType.Should().Be(TransactionTypes.Refund);
            refundTx.CashFlowDirection.Should().Be(CashFlowDirections.Out);
            refundTx.AmountYer.Should().Be(ret.TotalRefundAmount);

            return ret.ReturnId;
        });

        // 4) محاولة إلغاء الفاتورة أثناء وجود مرتجع فعال -> يجب أن يُرفض برمز 409 Conflict!
        var blockedCancelOrder = await Client.PutAsJsonAsync($"/api/orders/{orderInfo.OrderId}/cancel", new { Reason = "محاولة مرفوضة" });
        blockedCancelOrder.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 5) إلغاء المرتجع -> يتعطل سند الصرف ويعود المخزون لحالة ما بعد البيع
        var cancelRetRes = await Client.PutAsJsonAsync($"/api/orders/returns/{returnId}/cancel", new { Reason = "إلغاء المرتجع" });
        cancelRetRes.IsSuccessStatusCode.Should().BeTrue(await cancelRetRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var refundStillActive = await db.CashTransactions.AnyAsync(c => c.OrderReturnId == returnId && c.IsActive);
            refundStillActive.Should().BeFalse();

            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(stockAfterSale);
        });

        // 6) إلغاء الفاتورة المدفوعة بالكامل (الآن بدون مرتجعات) -> يعيد كامل المخزون ويعطّل الحزمة والتخصيصات وحركات الصندوق
        var cancelOrderRes = await Client.PutAsJsonAsync($"/api/orders/{orderInfo.OrderId}/cancel", new { Reason = "إلغاء فاتورة مدفوعة" });
        cancelOrderRes.IsSuccessStatusCode.Should().BeTrue(await cancelOrderRes.Content.ReadAsStringAsync());

        await ExecuteDbContextAsync(async db =>
        {
            var bal = await db.InventoryBalances.FirstAsync(b => b.LocationId == seed.LocationId && b.ProductId == seed.ProductId);
            bal.Quantity.Should().Be(seed.InitialStock);

            var activeOrderCash = await db.CashTransactions.AnyAsync(c => c.OrderId == orderInfo.OrderId && c.IsActive);
            activeOrderCash.Should().BeFalse();

            var activeAllocs = await db.PaymentAllocations.AnyAsync(a => a.OrderID == orderInfo.OrderId && a.IsActive);
            activeAllocs.Should().BeFalse();
        });
    }

    // 10. سند القبض بنظام FIFO على فاتورتين آجلتين مع سداد جزئي للثانية -> تحديث الأولى Paid والثانية Partial ومطابقة SQL Views
    [Fact]
    public async Task CustomerReceipt_FifoAcrossTwoOrdersWithPartialSecond_ShouldSetOrder1PaidOrder2PartialAndSyncViews()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var unit = await db.ProductUnits.Include(u => u.Product).FirstAsync(u => u.IsActive && u.Product.IsActive && u.SalePrice > 0);

            if (!await db.ProductPriceHistories.AnyAsync(p => p.UnitId == unit.UnitId && p.IsCurrent && p.IsActive && p.EffectiveCost > 0))
            {
                db.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    UnitId = unit.UnitId,
                    EffectivePrice = unit.SalePrice,
                    EffectiveCost = Math.Max(1m, unit.SalePrice / 2m),
                    ChangeDate = DateTime.UtcNow.AddDays(-1),
                    IsCurrent = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = user.UserId,
                    LastModified = DateTime.UtcNow,
                    UserModified = user.UserId
                });
            }

            var customer = new Customer
            {
                Name = $"عميل FIFO {Guid.NewGuid():N}"[..25],
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                DefaultCurrencyId = CurrencyConsts.YER,
                CreditLimit = 10_000_000m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            };
            db.Customers.Add(customer);

            var period = new Period
            {
                RegisterId = register.RegisterId,
                Name = "وردية FIFO",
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

            decimal qtyPerOrder = Math.Max(2m, Math.Ceiling(1_000m / unit.SalePrice));
            decimal initialStock = Math.Round((qtyPerOrder * 2m + 10m) * unit.PiecesPerUnit, 3);

            db.InventoryBalances.Add(new InventoryBalance
            {
                LocationId = register.LocationId,
                ProductId = unit.ProductId,
                Quantity = initialStock,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = user.UserId
            });

            await db.SaveChangesAsync();
            return new { user.UserId, user.Username, customer.CustomerId, period.PeriodId, unit.UnitId, QtyPerOrder = qtyPerOrder };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_ORDER", "CREATE_CUSTOMER_RECEIPT");

        // 1) إنشاء فاتورتين آجلتين لنفس العميل (الأولى أقدم، الثانية أحدث)
        var res1 = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = seed.CustomerId,
            Notes = "آجل 1",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = seed.QtyPerOrder } },
            Payments = (object?)null
        });
        res1.IsSuccessStatusCode.Should().BeTrue(await res1.Content.ReadAsStringAsync());
        string rec1 = JsonDocument.Parse(await res1.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var res2 = await Client.PostAsJsonAsync("/api/orders", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            CustomerId = seed.CustomerId,
            Notes = "آجل 2",
            Details = new[] { new { UnitId = seed.UnitId, Quantity = seed.QtyPerOrder } },
            Payments = (object?)null
        });
        res2.IsSuccessStatusCode.Should().BeTrue(await res2.Content.ReadAsStringAsync());
        string rec2 = JsonDocument.Parse(await res2.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetString()!;

        var orders = await ExecuteDbContextAsync(async db =>
        {
            var o1 = await db.Orders.FirstAsync(o => o.ReceiptNumber == rec1);
            var o2 = await db.Orders.FirstAsync(o => o.ReceiptNumber == rec2);
            return new { Order1Id = o1.OrderId, Order1Total = o1.TotalAmountYer, Order2Id = o2.OrderId, Order2Total = o2.TotalAmountYer };
        });

        // 2) سند قبض يسدد كامل الفاتورة الأولى + 100 ريال فقط من الفاتورة الثانية (FIFO)
        decimal partOnSecond = 100m;
        decimal paidViaReceipt = orders.Order1Total + partOnSecond;

        var receiptRes = await Client.PostAsJsonAsync($"/api/customers/{seed.CustomerId}/receipts", new
        {
            IdempotencyKey = Guid.NewGuid(),
            PeriodId = seed.PeriodId,
            Notes = "سداد FIFO جزئي",
            Payments = new[] { new { MethodId = PaymentMethodConsts.Cash, AccountId = SystemAccountConsts.MainCashAccountId, CurrencyId = CurrencyConsts.YER, Amount = paidViaReceipt, ReferenceNumber = (string?)null } },
            SpecificInvoiceIdsToPay = Array.Empty<int>()
        });
        receiptRes.StatusCode.Should().Be(HttpStatusCode.OK, await receiptRes.Content.ReadAsStringAsync());

        // 3) التحقق من تحديث الحالتين ودقة SQL Views
        await ExecuteDbContextAsync(async db =>
        {
            var o1 = await db.Orders.FirstAsync(o => o.OrderId == orders.Order1Id);
            var o2 = await db.Orders.FirstAsync(o => o.OrderId == orders.Order2Id);
            o1.PaymentStatusId.Should().Be(PaymentStatusConsts.Paid);    // الأولى سُددت بالكامل
            o2.PaymentStatusId.Should().Be(PaymentStatusConsts.Partial); // الثانية سُددت جزئياً

            // الأولى تختفي من View الفواتير المعلقة، والثانية تبقى بالمتبقي الدقيق
            (await db.View_CustomerOutstandingInvoices.AnyAsync(v => v.OrderID == orders.Order1Id)).Should().BeFalse();
            var o2Out = await db.View_CustomerOutstandingInvoices.FirstAsync(v => v.OrderID == orders.Order2Id);
            o2Out.RemainingDebtYER.Should().Be(orders.Order2Total - partOnSecond);

            var custView = await db.ViewCustomerFullDetails.FirstAsync(v => v.CustomerId == seed.CustomerId);
            custView.NetBalance.Should().Be(orders.Order2Total - partOnSecond);
        });
    }
}