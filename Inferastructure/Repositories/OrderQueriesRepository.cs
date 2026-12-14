using Application.DTOs.Application.Features.Orders.DTOs;
using Application.DTOs.Orders;
using Application.Features.Orders.Commands.CreateOrder;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;


namespace Infrastructure.Persistence.Repositories
{
    public class OrderQueries : IOrderQueries
    {
        private readonly AppDbContext _context;

        public OrderQueries(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<EnrichedItemDto>> GetEnrichedItemsAsync(IEnumerable<CreateOrderDetailCommand> requestedItems)
        {
            var unitIds = requestedItems.Select(x => x.UnitId).Distinct().ToList();

            // الاستعلام الموحد (يُضرب مرة واحدة فقط)
            var itemsFromDb = await _context.ProductUnits
                .AsNoTracking()
                .Where(u => unitIds.Contains(u.UnitId) && u.IsActive && u.Product.IsActive)
                .Select(u => new
                {
                    u.UnitId,
                    u.ProductId,
                    CategoryID = u.Product.CategoryId,
                    u.SalePrice,
                    u.PiecesPerUnit,
                    u.CurrencyId,
                    TaxClassID = u.Product.TaxClassId,
                    TaxCalculationType = u.Product.TaxClass.CalculationType,

                    // لقطة التكلفة החالية
                    IsReturnable = u.Product.IsReturnable,

                    DirectUnitCost = _context.ProductPriceHistories
                            .Where(h => h.UnitId == u.UnitId && h.IsCurrent == true && h.IsActive == true)
                            .Select(h => (decimal?)h.EffectiveCost)
                            .FirstOrDefault() ?? 0m,

                    BaseUnitCost = _context.ProductPriceHistories
                                       .Where(h => h.Unit.ProductId == u.ProductId
                                           && h.Unit.PiecesPerUnit == 1m
                                           && h.Unit.IsActive
                                           && h.IsCurrent == true
                                           && h.IsActive == true)
                                       .Select(h => (decimal?)h.EffectiveCost)
                                       .FirstOrDefault() ?? 0m
                }) .ToListAsync();

            // 1. إنشاء قاموس سريع البحث للكميات
            var requestedQuantities = requestedItems.GroupBy(r => r.UnitId).ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity));

            // دمج الكميات المطلوبة مן الموبايل עם البيانات المجلوبة 
            return itemsFromDb.Select(dbItem => new EnrichedItemDto(
                UnitId: dbItem.UnitId,
                Quantity: requestedQuantities[dbItem.UnitId],
                ProductID: dbItem.ProductId,
                PiecesPerUnit: dbItem.PiecesPerUnit,
                CategoryID: dbItem.CategoryID,
                SalePrice: dbItem.SalePrice,
                CurrencyID: dbItem.CurrencyId,
                TaxClassID: dbItem.TaxClassID,
                TaxCalculationType: dbItem.TaxCalculationType,
                IsReturnable: dbItem.IsReturnable,
                CurrentCost: dbItem.DirectUnitCost > 0m
                    ? dbItem.DirectUnitCost
                    : Math.Round(dbItem.BaseUnitCost * dbItem.PiecesPerUnit, 4)
                )).ToList();
        }
        public async Task<OrderFullDetailsDto?> GetOrderFullDetailsAsync(int? orderId, string? receiptNumber, CancellationToken cancellationToken = default)
        {
            // =========================================================
            // 🌟 القسم 1: جلب بيانات الفاتورة الرئيسية
            // =========================================================
            bool searchById = orderId.HasValue && orderId.Value > 0;
            string? cleanReceiptNo = !string.IsNullOrWhiteSpace(receiptNumber) ? receiptNumber.Trim() : null;

            // 1. حماية مبكرة إذا لم يُمرر لا معرف ولا رقم إيصال
            if (!searchById && cleanReceiptNo == null)
                return null;

            // 2. فصل شرط البحث لضمان Index Seek نقي في SQL Server
            var headerQuery = _context.Orders.AsNoTracking();
            headerQuery = searchById
                ? headerQuery.Where(o => o.OrderId == orderId!.Value)
                : headerQuery.Where(o => o.ReceiptNumber == cleanReceiptNo!);

            var header = await headerQuery
                .Select(o => new
                {
                    o.OrderId,
                    o.ReceiptNumber,
                    o.OrderDate,

                    o.PeriodId,
                    PeriodName = o.Period!.Name,
                    LocationId = o.Period.Register.LocationId,
                    LocationName = o.Period.Register.Location.LocationName,

                    CashierUserId = o.CreatedBy,
                    CashierUsername = o.CreatedByNavigation.Username,

                    o.CustomerId,
                    CustomerName = o.Customer != null ? o.Customer.Name : null,
                    CustomerPhone = o.Customer != null ? o.Customer.Phone : null,

                    o.OrderTypeId,
                    OrderTypeName = o.OrderType.TypeName,
                    o.OrderStatusId,
                    OrderStatusName = o.OrderStatus.StatusName,
                    o.PaymentStatusId,
                    PaymentStatusName = o.PaymentStatus.StatusName,

                    o.TotalAmountYer,
                    o.DiscountAmount,
                    o.TaxAmount,
                    o.Notes,
                    o.IsActive,

                    // إجمالي قيمة المرتجعات الفعالة السابقة
                    TotalReturnedYER = o.OrderReturns
                        .Where(r => r.IsActive)
                        .Sum(r => (decimal?)r.TotalRefundAmount) ?? 0m,

                    // إجمالي المبالغ المستردة نقداً من الصندوق للمرتجعات
                    CashRefundedYER = o.OrderReturns
                        .Where(r => r.IsActive)
                        .SelectMany(r => r.CashTransactions)
                       .Where(ct => ct.IsActive && !ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.Out && ct.TransactionType == TransactionTypes.Refund)
                        .Sum(ct => (decimal?)ct.AmountYer) ?? 0m
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (header == null)
                return null;

            int targetOrderId = header.OrderId;

            // =========================================================
            // 🌟 القسم 2: جلب سطور الأصناف المباعة مع الكميات المرتجعة والتالفة
            // =========================================================
            var rawItems = await _context.OrderDetails
                .AsNoTracking()
                .Where(d => d.OrderId == targetOrderId && (d.IsActive || !header.IsActive))
                .OrderBy(d => d.OrderDetailId)
                .Select(d => new
                {
                    d.OrderDetailId,
                    d.UnitId,
                    UnitName = d.Unit.UnitName,
                    Barcode = d.Unit.Barcode,
                    ProductId = d.Unit.ProductId,
                    ProductName = d.Unit.Product.Name,
                    IsReturnable = d.IsReturnableSnapshot,
                    d.PiecesPerUnitSnapshot,
                    d.Quantity,
                    d.UnitPrice,
                    d.CurrencyId,
                    CurrencyCode = d.Currency.CurrencyCode,
                    d.ExchangeRate,
                    d.DiscountAmount,
                    d.IsFreeItem,
                    d.PromoId,
                    d.TaxTypeSnapshot,
                    d.TaxValueSnapshot,
                    d.TaxAmountYer,
                    d.SubTotalBaseYer,

                    PrevReturnedQty = d.OrderReturnItems
                        .Where(ori => ori.IsActive && ori.Return.IsActive)
                        .Sum(ori => (decimal?)ori.QuantityReturned) ?? 0m,

                    PrevDamagedQty = d.OrderReturnItems
                        .Where(ori => ori.IsActive && ori.Return.IsActive)
                        .Sum(ori => (decimal?)ori.DamagedQuantity) ?? 0m
                })
                .ToListAsync(cancellationToken);

            var itemsDto = rawItems.Select(i =>
            {
                decimal remQty = Math.Max(0m, Math.Round(i.Quantity - i.PrevReturnedQty, 3));
                decimal unitRefundPrice = i.Quantity > 0
                    ? MoneyCalculator.RoundDecimal(i.SubTotalBaseYer / i.Quantity)
                    : 0m;

                return new OrderDetailItemDto(
                    OrderDetailId: i.OrderDetailId,
                    UnitId: i.UnitId,
                    UnitName: i.UnitName,
                    Barcode: i.Barcode,
                    ProductId: i.ProductId,
                    ProductName: i.ProductName,
                    IsReturnable: i.IsReturnable,
                    PiecesPerUnitSnapshot: i.PiecesPerUnitSnapshot,
                    OriginalQuantity: i.Quantity,
                    PreviouslyReturnedQuantity: i.PrevReturnedQty,
                    PreviouslyDamagedQuantity: i.PrevDamagedQty,
                    RemainingReturnableQuantity: remQty,
                    UnitPrice: i.UnitPrice,
                    CurrencyId: i.CurrencyId,
                    CurrencyCode: i.CurrencyCode,
                    ExchangeRate: i.ExchangeRate,
                    DiscountAmountYER: i.DiscountAmount,
                    IsFreeItem: i.IsFreeItem,
                    PromoId: i.PromoId,
                    TaxTypeSnapshot: i.TaxTypeSnapshot,
                    TaxValueSnapshot: i.TaxValueSnapshot,
                    TaxAmountYER: i.TaxAmountYer,
                    SubTotalBaseYER: i.SubTotalBaseYer,
                    UnitRefundPriceYER: unitRefundPrice
                );
            }).ToList();

            // =========================================================
            // 🌟 القسم 3: جلب دفعات الفاتورة وحساب الملخص المالي النهائي
            // =========================================================
            var paymentsDto = await _context.PaymentAllocations
                .AsNoTracking()
                .Where(a => a.OrderID == targetOrderId
                         && a.IsActive
                         && a.CashTransaction.IsActive
                         && a.CashTransaction.IsIncome
                         && a.CashTransaction.CashFlowDirection == CashFlowDirections.In
                         && (a.CashTransaction.TransactionType == TransactionTypes.Receipt || a.CashTransaction.TransactionType == TransactionTypes.Sale)
                         && a.PaymentBatch.IsActive)
                .OrderBy(a => a.AllocationDate)
                .ThenBy(a => a.AllocationID)
                .Select(a => new OrderPaymentAllocationDto(
                    a.AllocationID,
                    a.TransactionID,
                    a.CashTransaction.PaymentMethod.MethodName,
                    a.CashTransaction.Account.AccountName,
                    a.CashTransaction.Currency.CurrencyCode,
                    a.CashTransaction.OriginalAmount,
                    a.CashTransaction.ExchangeRateUsed,
                    a.AllocatedAmount,
                    a.AllocationDate,
                    a.CashTransaction.ReferenceNumber
                ))
                .ToListAsync(cancellationToken);

            // =========================================================
            // 💰 المعادلات المحاسبية للملخص المالي
            // =========================================================
            decimal totalReturnedYER = MoneyCalculator.RoundDecimal(header.TotalReturnedYER);
            decimal cashRefundedYER = MoneyCalculator.RoundDecimal(header.CashRefundedYER);
            decimal grossPaidYER = MoneyCalculator.RoundDecimal(paymentsDto.Sum(p => p.AllocatedAmountYER));

            decimal netOrderAmountYER = Math.Max(0m, MoneyCalculator.RoundDecimal(header.TotalAmountYer - totalReturnedYER));
            decimal netPaidAmountYER = MoneyCalculator.RoundDecimal(grossPaidYER - cashRefundedYER);
            decimal remainingDebtYER = Math.Max(0m, MoneyCalculator.RoundDecimal(netOrderAmountYER - netPaidAmountYER));

            return new OrderFullDetailsDto(
                OrderId: header.OrderId,
                ReceiptNumber: header.ReceiptNumber,
                OrderDate: header.OrderDate,
                PeriodId: header.PeriodId,
                PeriodName: header.PeriodName,
                LocationId: header.LocationId,
                LocationName: header.LocationName,
                CashierUserId: header.CashierUserId,
                CashierUsername: header.CashierUsername,
                CustomerId: header.CustomerId,
                CustomerName: header.CustomerName,
                CustomerPhone: header.CustomerPhone,
                OrderTypeId: header.OrderTypeId,
                OrderTypeName: header.OrderTypeName,
                OrderStatusId: header.OrderStatusId,
                OrderStatusName: header.OrderStatusName,
                PaymentStatusId: header.PaymentStatusId,
                PaymentStatusName: header.PaymentStatusName,
                TotalAmountYER: header.TotalAmountYer,
                TotalDiscountAmountYER: header.DiscountAmount,
                TotalTaxAmountYER: header.TaxAmount,
                TotalReturnedAmountYER: totalReturnedYER,
                NetOrderAmountYER: netOrderAmountYER,
                NetPaidAmountYER: netPaidAmountYER,
                RemainingDebtYER: remainingDebtYER,
                Notes: header.Notes,
                IsActive: header.IsActive,
                Items: itemsDto,
                Payments: paymentsDto
            );
        }
        public async Task<OrderReturnFullDetailsDto?> GetOrderReturnFullDetailsAsync(int? returnId,string? returnNumber,CancellationToken cancellationToken = default)
        {
            bool searchById = returnId.HasValue && returnId.Value > 0;
            string? cleanReturnNo = !string.IsNullOrWhiteSpace(returnNumber) ? returnNumber.Trim() : null;

            if (!searchById && cleanReturnNo == null)
                return null;

            // =========================================================
            // 1. الاستعلام الأول: جلب رأس المرتجع (بشرط مفصول لضمان Index Seek نقي)
            // =========================================================
            var headerQuery = _context.OrderReturns.AsNoTracking();
            headerQuery = searchById
                ? headerQuery.Where(r => r.ReturnId == returnId!.Value)
                : headerQuery.Where(r => r.ReturnNumber == cleanReturnNo!);

            var header = await headerQuery
                .Select(r => new
                {
                    r.ReturnId,
                    r.ReturnNumber,
                    r.ReturnDate,
                    r.OrderId,
                    OriginalReceiptNumber = r.Order.ReceiptNumber,
                    OriginalOrderDate = r.Order.OrderDate,
                    r.PeriodId,
                    PeriodName = r.Period.Name,
                    LocationId = r.Period.Register.LocationId,
                    LocationName = r.Period.Register.Location.LocationName,
                    CashierUserId = r.CreatedBy,
                    CashierUsername = r.CreatedByUser.Username, // تأكد من الاسم في OrderReturn
                    CustomerId = r.Order.CustomerId,
                    CustomerName = r.Order.Customer != null ? r.Order.Customer.Name : "عميل نقدي عابر",
                    CustomerPhone = r.Order.Customer != null ? r.Order.Customer.Phone : null,
                    r.RefundStatusId,
                    RefundStatusName = r.RefundStatus.StatusName,
                    r.TotalRefundAmount,
                    r.Notes,
                    r.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (header == null) return null;

            int targetReturnId = header.ReturnId;

            // =========================================================
            // 2. الاستعلام الثاني: جلب تفاصيل الأصناف المرتجعة مرتبةً بثبات
            // =========================================================
            var rawItems = await _context.OrderReturnItems
                .AsNoTracking()
                 .Where(ori => ori.ReturnId == targetReturnId && (ori.IsActive || !header.IsActive))
                .OrderBy(ori => ori.ReturnItemId)
                .Select(ori => new
                {
                    ori.ReturnItemId,
                    ori.OrderDetailId,
                    ori.OrderDetail.UnitId,
                    UnitName = ori.OrderDetail.Unit.UnitName,
                    Barcode = ori.OrderDetail.Unit.Barcode,
                    ProductId = ori.OrderDetail.Unit.ProductId,
                    ProductName = ori.OrderDetail.Unit.Product.Name,
                    ori.OrderDetail.PiecesPerUnitSnapshot,
                    ori.QuantityReturned,
                    ori.DamagedQuantity,
                    ori.ReasonTypeId,
                    ReasonCode = ori.ReasonType.Code,
                    ReasonDescription = ori.ReasonType.Description,
                    ori.ReturnPrice,
                    ori.SubTotalRefundYer
                })
                .ToListAsync(cancellationToken);

            var itemsDto = rawItems.Select(i => new OrderReturnItemDetailsDto(
                ReturnItemId: i.ReturnItemId,
                OrderDetailId: i.OrderDetailId,
                UnitId: i.UnitId,
                UnitName: i.UnitName,
                Barcode: i.Barcode,
                ProductId: i.ProductId,
                ProductName: i.ProductName,
                PiecesPerUnitSnapshot: i.PiecesPerUnitSnapshot,
                QuantityReturned: i.QuantityReturned,
                DamagedQuantity: i.DamagedQuantity,
                GoodQuantityRestocked: Math.Max(0m, Math.Round(i.QuantityReturned - i.DamagedQuantity, 3)),
                ReasonTypeId: i.ReasonTypeId,
                ReasonCode: i.ReasonCode,
                ReasonDescription: i.ReasonDescription,
                ReturnPriceYER: i.ReturnPrice,
                SubTotalRefundYER: i.SubTotalRefundYer
            )).ToList();

            // =========================================================
            // 3. الاستعلام الثالث: جلب حركات الصرف النقدي المرتبطة بالمرتجع
            // =========================================================
            var cashRefundsDto = await _context.CashTransactions
                .AsNoTracking()
                .Where(ct => ct.OrderReturnId == targetReturnId
                          && ct.IsActive
                          && !ct.IsIncome
                          && ct.CashFlowDirection == CashFlowDirections.Out
                          && ct.TransactionType == TransactionTypes.Refund)
                .OrderBy(ct => ct.TransactionDate)
                .ThenBy(ct => ct.TransactionId)
                .Select(ct => new OrderReturnCashRefundDto(
                    ct.TransactionId,
                    ct.PaymentMethod.MethodName,
                    ct.Account.AccountName,
                    ct.Currency.CurrencyCode,
                    ct.AmountYer,
                    ct.TransactionDate,
                    ct.ReferenceNumber
                ))
                .ToListAsync(cancellationToken);

            // =========================================================
            // 💰 4. حساب التقسيم المالي النهائي للمرتجع
            // =========================================================
            decimal cashRefundedYER = MoneyCalculator.RoundDecimal(cashRefundsDto.Sum(c => c.AmountYER));
            decimal deductedFromDebtYER = Math.Max(0m, MoneyCalculator.RoundDecimal(header.TotalRefundAmount - cashRefundedYER));

            return new OrderReturnFullDetailsDto(
                ReturnId: header.ReturnId,
                ReturnNumber: header.ReturnNumber,
                ReturnDate: header.ReturnDate,
                OriginalOrderId: header.OrderId,
                OriginalReceiptNumber: header.OriginalReceiptNumber,
                OriginalOrderDate: header.OriginalOrderDate,
                PeriodId: header.PeriodId,
                PeriodName: header.PeriodName,
                LocationId: header.LocationId,
                LocationName: header.LocationName,
                CashierUserId: header.CashierUserId,
                CashierUsername: header.CashierUsername,
                CustomerId: header.CustomerId,
                CustomerName: header.CustomerName,
                CustomerPhone: header.CustomerPhone,
                RefundStatusId: header.RefundStatusId,
                RefundStatusName: header.RefundStatusName,
                TotalRefundAmountYER: header.TotalRefundAmount,
                CashRefundedFromDrawerYER: cashRefundedYER,
                DeductedFromDebtYER: deductedFromDebtYER,
                Notes: header.Notes,
                IsActive: header.IsActive,
                Items: itemsDto,
                CashRefunds: cashRefundsDto
            );
        }
        public async Task<PagedResult<OrderListItemDto>> GetOrdersPagedAsync(string? searchTerm, int? periodId, int? locationId, int? customerId, int? paymentStatusId, int? cashierUserId, DateTime? fromDate, DateTime? toDate, bool? isActive, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            // =========================================================
            // 🛡️ 1. تطبيع وحماية أرقام الصفحات مبكراً (قبل أي خروج مبكر)
            // =========================================================
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;
            if (pageNumber < 1) pageNumber = 1;

            // =========================================================
            // 🌟 2. تجهيز الاستعلام الأساسي بدون تنفيذ (Deferred Execution)
            // =========================================================
            var query = _context.Orders
                .AsNoTracking()
                .AsQueryable();

            // =========================================================
            // 🔒 3. فلترة حماية الصلاحيات (Security Filter)
            // =========================================================
            if (cashierUserId.HasValue && cashierUserId.Value > 0)
            {
                query = query.Where(o => o.CreatedBy == cashierUserId.Value);
            }

            // =========================================================
            // 🔍 4. تطبيق الفلاتر ديناميكياً
            // =========================================================

            // أ) البحث النصي الذكي (رقم الفاتورة، اسم العميل، أو بداية رقم الهاتف لاستغلال الفهرس)
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(o =>
                    o.ReceiptNumber.StartsWith(term) ||
                    (o.Customer != null && (o.Customer.Name.Contains(term) || o.Customer.Phone.StartsWith(term))));
            }

            // ب) فلترة حسب الوردية
            if (periodId.HasValue && periodId.Value > 0)
            {
                query = query.Where(o => o.PeriodId == periodId.Value);
            }

            // ج) فلترة حسب الفرع/الموقع (LocationId)
            if (locationId.HasValue && locationId.Value > 0)
            {
                query = query.Where(o => o.Period.Register.LocationId == locationId.Value);
            }

            // د) فلترة حسب عميل محدد
            if (customerId.HasValue && customerId.Value > 0)
            {
                query = query.Where(o => o.CustomerId == customerId.Value);
            }

            // هـ) فلترة حسب حالة الدفع
            if (paymentStatusId.HasValue && paymentStatusId.Value > 0)
            {
                query = query.Where(o => o.PaymentStatusId == paymentStatusId.Value);
            }

            // و) فلترة حسب النطاق الزمني (باستخدام < مع بداية اليوم التالي لضمان الدقة التامة)
            if (fromDate.HasValue)
            {
                DateTime startOfDay = fromDate.Value.Date;
                query = query.Where(o => o.OrderDate >= startOfDay);
            }

            if (toDate.HasValue)
            {
                DateTime startOfNextDay = toDate.Value.Date.AddDays(1);
                query = query.Where(o => o.OrderDate < startOfNextDay); // 🌟 < بدلاً من <=
            }

            // ز) فلترة حسب الفعالية (IsActive)
            if (isActive.HasValue)
            {
                query = query.Where(o => o.IsActive == isActive.Value);
            }

            // =========================================================
            // 📊 5. حساب العدد الكلي للسجلات المطابقة للفلتر
            // =========================================================
            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<OrderListItemDto>
                {
                    Items = Array.Empty<OrderListItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            // ضبط رقم الصفحة الأقصى بناءً على النتائج الفعلية
            int maxPageNumber = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPageNumber) pageNumber = maxPageNumber;

            // =========================================================
            // 🚀 6. الترتيب، التقطيع (Skip/Take)، والـ Projection المباشر
            // =========================================================
            var items = await query
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(o => new OrderListItemDto(
                    o.OrderId,
                    o.ReceiptNumber,
                    o.OrderDate,
                    o.PeriodId,
                    o.Period.Name,
                    o.Period.Register.Location.LocationName,
                    o.CreatedByNavigation.Username,
                    o.CustomerId,
                    o.Customer != null ? o.Customer.Name : "عميل نقدي عابر",
                    o.OrderStatusId,
                    o.OrderStatus.StatusName,
                    o.PaymentStatusId,
                    o.PaymentStatus.StatusName,
                    o.TotalAmountYer,
                    o.DiscountAmount,
                    o.TaxAmount,
                    o.OrderDetails.Count(d => d.IsActive),
                    o.OrderReturns.Any(r => r.IsActive),
                    o.IsActive
                ))
                .ToListAsync(cancellationToken);

            // =========================================================
            // 📦 7. إرجاع النتيجة النهائية
            // =========================================================
            return new PagedResult<OrderListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }
        public async Task<PagedResult<OrderReturnListItemDto>> GetOrderReturnsPagedAsync(string? searchTerm,int? originalOrderId,int? periodId, int? locationId, int? customerId,int? refundStatusId, int? cashierUserId, DateTime? fromDate,DateTime? toDate, bool? isActive,int pageNumber,int pageSize,CancellationToken cancellationToken = default)
        {
            // =========================================================
            // 🌟 1. تجهيز الاستعلام الأساسي (بدون تنفيذ)
            // =========================================================
            var query = _context.OrderReturns
                .AsNoTracking()
                .AsQueryable();

            if (cashierUserId.HasValue && cashierUserId.Value > 0)
                query = query.Where(r => r.CreatedBy == cashierUserId.Value);

            // =========================================================
            // 🔍 2. تطبيق الفلاتر ديناميكياً
            // =========================================================

            // أ) البحث النصي: في رقم المرتجع (RET-...) أو رقم الفاتورة الأصلية (INV-...) أو اسم العميل
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(r =>
                    r.ReturnNumber.StartsWith(term) || // StartsWith أسرع من Contains للأرقام التسلسلية
                    r.Order.ReceiptNumber.StartsWith(term) ||
                    (r.Order.Customer != null && (r.Order.Customer.Name.Contains(term) || r.Order.Customer.Phone.StartsWith(term))));
            }

            // ب) فلترة دقيقة بالأرقام المعرفة (IDs)
            if (originalOrderId.HasValue && originalOrderId.Value > 0)
                query = query.Where(r => r.OrderId == originalOrderId.Value);

            if (periodId.HasValue && periodId.Value > 0)
                query = query.Where(r => r.PeriodId == periodId.Value);

            if (locationId.HasValue && locationId.Value > 0)
                query = query.Where(r => r.Period.Register.LocationId == locationId.Value);

            if (customerId.HasValue && customerId.Value > 0)
                query = query.Where(r => r.Order.CustomerId == customerId.Value);

            if (refundStatusId.HasValue && refundStatusId.Value > 0)
                query = query.Where(r => r.RefundStatusId == refundStatusId.Value);

            // ج) فلترة النطاق الزمني (SARGable Date Range)
            if (fromDate.HasValue)
            {
                DateTime startOfDay = fromDate.Value.Date;
                query = query.Where(r => r.ReturnDate >= startOfDay);
            }

            if (toDate.HasValue)
            {
                DateTime startOfNextDay = toDate.Value.Date.AddDays(1);
                query = query.Where(r => r.ReturnDate < startOfNextDay);
            }

            // د) فلترة الحالة
            if (isActive.HasValue)
                query = query.Where(r => r.IsActive == isActive.Value);

            // =========================================================
            // 🛡️ 3. حماية أرقام الصفحات (Safeguards)
            // =========================================================
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            // =========================================================
            // 📊 4. حساب العدد الكلي (Total Count)
            // =========================================================
            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<OrderReturnListItemDto>
                {
                    Items = Array.Empty<OrderReturnListItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            int maxPageNumber = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPageNumber) pageNumber = maxPageNumber;

            // =========================================================
            // 🚀 5. الترتيب، التقطيع، والـ Projection النهائي
            // =========================================================
            var items = await query
                .OrderByDescending(r => r.ReturnDate)
                .ThenByDescending(r => r.ReturnId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new OrderReturnListItemDto(
                    r.ReturnId,
                    r.ReturnNumber,
                    r.ReturnDate,
                    r.OrderId,
                    r.Order.ReceiptNumber,
                    r.Period.Name,
                    r.Period.Register.Location.LocationName,
                    r.CreatedByUser.Username, // (أو CreatedByNavigation حسب الكلاس لديك)
                    r.Order.Customer != null ? r.Order.Customer.Name : "عميل نقدي عابر",
                    r.RefundStatusId,
                    r.RefundStatus.StatusName,
                    r.TotalRefundAmount,
                    // جلب عدد الأصناف المرتجعة في هذا الإيصال فقط
                    r.OrderReturnItems.Count(ori => ori.IsActive),
                    r.IsActive
                ))
                .ToListAsync(cancellationToken);

            // =========================================================
            // 📦 6. تغليف النتيجة
            // =========================================================
            return new PagedResult<OrderReturnListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }
    }
}
