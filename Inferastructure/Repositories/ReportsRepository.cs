using Application.DTOs.Reports.SalesReports;
using Application.DTOs.Reports.StatementsReport;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using Application.DTOs.Reports.OperationalReports;
using Application.Interfaces.Services;

namespace Inferastructure.Repositories;

public class ReportsRepository : IReportsRepository
{
    private readonly AppDbContext _dbContext;
    private readonly IDateTimeProvider _dateTime;

    public ReportsRepository(AppDbContext dbContext, IDateTimeProvider dateTime)
    {
        _dbContext = dbContext;
        _dateTime = dateTime;
    }

    // =========================================================================
    // 1. ملخص المبيعات والربحية اليومي / الشهري
    // =========================================================================
    public async Task<SalesSummaryReportDto> GetSalesSummaryAsync(
        DateTime fromDate,
        DateTime toDate,
        string groupBy,
        int? locationId,
        int? cashierUserId,
        CancellationToken cancellationToken = default)
    {
        DateTime start = fromDate.Date;
        DateTime endExclusive = toDate.Date.AddDays(1);
        bool isMonthly = string.Equals(groupBy, "Month", StringComparison.OrdinalIgnoreCase);
        string normalizedGroupBy = isMonthly ? "Month" : "Day";

        // 1) تجميع المبيعات في SQL Server مباشرة حسب اليوم أو الشهر
        var ordersQuery = _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.IsActive && o.OrderDate >= start && o.OrderDate < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            ordersQuery = ordersQuery.Where(o => o.Period.Register.LocationId == locationId.Value);

        if (cashierUserId.HasValue && cashierUserId.Value > 0)
            ordersQuery = ordersQuery.Where(o => o.Period.OpenedByUserId == cashierUserId.Value);

        var orderGroups = isMonthly
            ? await ordersQuery
                .GroupBy(o => new { o.OrderDate.Year, o.OrderDate.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Day = 1,
                    OrdersCount = g.Count(),
                    GrossSalesIncTax = g.Sum(o => o.TotalAmountYer),
                    TaxAmount = g.Sum(o => o.TaxAmount),
                    DiscountAmount = g.Sum(o => o.DiscountAmount),
                    TotalCost = g.Sum(o => o.TotalCostYER)
                })
                .ToListAsync(cancellationToken)
            : await ordersQuery
                .GroupBy(o => new { o.OrderDate.Year, o.OrderDate.Month, o.OrderDate.Day })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    g.Key.Day,
                    OrdersCount = g.Count(),
                    GrossSalesIncTax = g.Sum(o => o.TotalAmountYer),
                    TaxAmount = g.Sum(o => o.TaxAmount),
                    DiscountAmount = g.Sum(o => o.DiscountAmount),
                    TotalCost = g.Sum(o => o.TotalCostYER)
                })
                .ToListAsync(cancellationToken);

        // 2) تجميع رؤوس المرتجعات (عدد المرتجعات + إجمالي الاسترداد شامل جبر الكسور)
        var returnsQuery = _dbContext.OrderReturns
            .AsNoTracking()
            .Where(r => r.IsActive && r.ReturnDate >= start && r.ReturnDate < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            returnsQuery = returnsQuery.Where(r => r.Period.Register.LocationId == locationId.Value);

        if (cashierUserId.HasValue && cashierUserId.Value > 0)
            returnsQuery = returnsQuery.Where(r => r.Period.OpenedByUserId == cashierUserId.Value);

        var returnHeadGroups = isMonthly
            ? await returnsQuery
                .GroupBy(r => new { r.ReturnDate.Year, r.ReturnDate.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Day = 1,
                    ReturnsCount = g.Count(),
                    TotalRefundIncTax = g.Sum(r => r.TotalRefundAmount)
                })
                .ToListAsync(cancellationToken)
            : await returnsQuery
                .GroupBy(r => new { r.ReturnDate.Year, r.ReturnDate.Month, r.ReturnDate.Day })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    g.Key.Day,
                    ReturnsCount = g.Count(),
                    TotalRefundIncTax = g.Sum(r => r.TotalRefundAmount)
                })
                .ToListAsync(cancellationToken);

        // 3) تجميع الضريبة المستردة وتكلفة البضاعة السليمة والتالفة من سطور المرتجعات في SQL
        var returnItemsQuery = _dbContext.OrderReturnItems
            .AsNoTracking()
            .Where(ri => ri.IsActive && ri.Return.IsActive
                      && ri.Return.ReturnDate >= start && ri.Return.ReturnDate < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            returnItemsQuery = returnItemsQuery.Where(ri => ri.Return.Period.Register.LocationId == locationId.Value);

        if (cashierUserId.HasValue && cashierUserId.Value > 0)
            returnItemsQuery = returnItemsQuery.Where(ri => ri.Return.Period.OpenedByUserId == cashierUserId.Value);

        var returnItemGroups = isMonthly
            ? await returnItemsQuery
                .GroupBy(ri => new { ri.Return.ReturnDate.Year, ri.Return.ReturnDate.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Day = 1,
                    ReturnedTax = g.Sum(ri => ri.OrderDetail.Quantity > 0m
                        ? ri.OrderDetail.TaxAmountYer * (ri.QuantityReturned / ri.OrderDetail.Quantity)
                        : 0m),
                    RestockedCost = g.Sum(ri => (ri.QuantityReturned - ri.DamagedQuantity) * ri.OrderDetail.UnitCostSnapshot),
                    DamagedCost = g.Sum(ri => ri.DamagedQuantity * ri.OrderDetail.UnitCostSnapshot)
                })
                .ToListAsync(cancellationToken)
            : await returnItemsQuery
                .GroupBy(ri => new { ri.Return.ReturnDate.Year, ri.Return.ReturnDate.Month, ri.Return.ReturnDate.Day })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    g.Key.Day,
                    ReturnedTax = g.Sum(ri => ri.OrderDetail.Quantity > 0m
                        ? ri.OrderDetail.TaxAmountYer * (ri.QuantityReturned / ri.OrderDetail.Quantity)
                        : 0m),
                    RestockedCost = g.Sum(ri => (ri.QuantityReturned - ri.DamagedQuantity) * ri.OrderDetail.UnitCostSnapshot),
                    DamagedCost = g.Sum(ri => ri.DamagedQuantity * ri.OrderDetail.UnitCostSnapshot)
                })
                .ToListAsync(cancellationToken);

        // 4) تفصيل التحصيل الفوري حسب طريقة الدفع للفواتير والمرتجعات خلال الفترة
        var orderCashQuery = _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive
                      && ct.TransactionDate >= start && ct.TransactionDate < endExclusive
                      && (ct.OrderId.HasValue || ct.OrderReturnId.HasValue));

        if (locationId.HasValue && locationId.Value > 0)
            orderCashQuery = orderCashQuery.Where(ct => ct.Period != null && ct.Period.Register.LocationId == locationId.Value);

        if (cashierUserId.HasValue && cashierUserId.Value > 0)
            orderCashQuery = orderCashQuery.Where(ct => ct.Period != null && ct.Period.OpenedByUserId == cashierUserId.Value);

        var paymentMethodSums = await orderCashQuery
            .GroupBy(ct => ct.MethodId)
            .Select(g => new
            {
                MethodId = g.Key,
                NetCollected = g.Sum(ct => ct.IsIncome ? ct.AmountYer : -ct.AmountYer)
            })
            .ToListAsync(cancellationToken);

        // 5) دمج كل الفترات (الأيام أو الشهور) وبناء الـ Buckets المرتبة زمنياً
        var allDates = orderGroups.Select(x => new DateTime(x.Year, x.Month, x.Day))
            .Concat(returnHeadGroups.Select(x => new DateTime(x.Year, x.Month, x.Day)))
            .Distinct()
            .OrderBy(d => d)
            .ToList();

        var orderMap = orderGroups.ToDictionary(x => new DateTime(x.Year, x.Month, x.Day));
        var retHeadMap = returnHeadGroups.ToDictionary(x => new DateTime(x.Year, x.Month, x.Day));
        var retItemMap = returnItemGroups.ToDictionary(x => new DateTime(x.Year, x.Month, x.Day));

        var buckets = new List<SalesSummaryBucketDto>(allDates.Count);

        foreach (var date in allDates)
        {
            orderMap.TryGetValue(date, out var o);
            retHeadMap.TryGetValue(date, out var rh);
            retItemMap.TryGetValue(date, out var ri);

            int ordersCount = o?.OrdersCount ?? 0;
            int returnsCount = rh?.ReturnsCount ?? 0;

            decimal grossIncTax = MoneyCalculator.RoundDecimal(o?.GrossSalesIncTax ?? 0m);
            decimal grossTax = MoneyCalculator.RoundDecimal(o?.TaxAmount ?? 0m);
            decimal grossBeforeTax = MoneyCalculator.RoundDecimal(grossIncTax - grossTax);
            decimal discounts = MoneyCalculator.RoundDecimal(o?.DiscountAmount ?? 0m);
            decimal grossCost = MoneyCalculator.RoundDecimal(o?.TotalCost ?? 0m);

            decimal returnsIncTax = MoneyCalculator.RoundDecimal(rh?.TotalRefundIncTax ?? 0m);
            decimal returnsTax = MoneyCalculator.RoundDecimal(ri?.ReturnedTax ?? 0m);
            decimal returnsBeforeTax = MoneyCalculator.RoundDecimal(returnsIncTax - returnsTax);
            decimal restockedCost = MoneyCalculator.RoundDecimal(ri?.RestockedCost ?? 0m);
            decimal damagedCost = MoneyCalculator.RoundDecimal(ri?.DamagedCost ?? 0m);

            decimal netBeforeTax = MoneyCalculator.RoundDecimal(grossBeforeTax - returnsBeforeTax);
            decimal netTax = MoneyCalculator.RoundDecimal(grossTax - returnsTax);
            decimal netIncTax = MoneyCalculator.RoundDecimal(grossIncTax - returnsIncTax);
            decimal netCogs = MoneyCalculator.RoundDecimal(grossCost - restockedCost);
            decimal grossProfit = MoneyCalculator.RoundDecimal(netBeforeTax - netCogs);
            decimal marginPct = netBeforeTax > 0m ? Math.Round((grossProfit / netBeforeTax) * 100m, 2) : 0m;
            decimal avgOrder = ordersCount > 0 ? MoneyCalculator.RoundDecimal(grossIncTax / ordersCount) : 0m;

            buckets.Add(new SalesSummaryBucketDto(
                PeriodKey: isMonthly? date.ToString("yyyy-MM", CultureInfo.InvariantCulture): date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), PeriodStartDate: date,
                OrdersCount: ordersCount,
                ReturnsCount: returnsCount,
                GrossSalesBeforeTaxYER: grossBeforeTax,
                TotalDiscountsYER: discounts,
                GrossSalesTaxYER: grossTax,
                GrossSalesIncludingTaxYER: grossIncTax,
                ReturnsBeforeTaxYER: returnsBeforeTax,
                ReturnsTaxYER: returnsTax,
                TotalReturnsIncludingTaxYER: returnsIncTax,
                NetSalesBeforeTaxYER: netBeforeTax,
                NetTaxYER: netTax,
                NetSalesIncludingTaxYER: netIncTax,
                GrossCostOfGoodsSoldYER: grossCost,
                RestockedReturnsCostYER: restockedCost,
                NetCostOfGoodsSoldYER: netCogs,
                DamagedReturnsCostYER: damagedCost,
                GrossProfitYER: grossProfit,
                ProfitMarginPercent: marginPct,
                AverageOrderValueYER: avgOrder
            ));
        }

        // 6) الإجماليات الكلية للفترة
        int totalOrders = buckets.Sum(b => b.OrdersCount);
        int totalReturns = buckets.Sum(b => b.ReturnsCount);

        decimal grandGrossBeforeTax = MoneyCalculator.RoundDecimal(buckets.Sum(b => b.GrossSalesBeforeTaxYER));
        decimal grandDiscounts = MoneyCalculator.RoundDecimal(buckets.Sum(b => b.TotalDiscountsYER));
        decimal grandGrossTax = MoneyCalculator.RoundDecimal(buckets.Sum(b => b.GrossSalesTaxYER));
        decimal grandGrossIncTax = MoneyCalculator.RoundDecimal(buckets.Sum(b => b.GrossSalesIncludingTaxYER));

        // حساب إجماليات المرتجعات من المجاميع الخام مباشرة قبل التقريب
        decimal grandRetTax = MoneyCalculator.RoundDecimal(returnItemGroups.Sum(x => x.ReturnedTax));
        decimal grandRetIncTax = MoneyCalculator.RoundDecimal(returnHeadGroups.Sum(x => x.TotalRefundIncTax));
        decimal grandRetBeforeTax = MoneyCalculator.RoundDecimal(grandRetIncTax - grandRetTax);

        decimal grandNetBeforeTax = MoneyCalculator.RoundDecimal(grandGrossBeforeTax - grandRetBeforeTax);
        decimal grandNetTax = MoneyCalculator.RoundDecimal(grandGrossTax - grandRetTax);
        decimal grandNetIncTax = MoneyCalculator.RoundDecimal(grandGrossIncTax - grandRetIncTax);

        decimal grandGrossCogs = MoneyCalculator.RoundDecimal(buckets.Sum(b => b.GrossCostOfGoodsSoldYER));

        // حساب تكلفة المرتجعات السليمة والتالفة من المجاميع الخام مباشرة
        decimal grandRestockedCost = MoneyCalculator.RoundDecimal(returnItemGroups.Sum(x => x.RestockedCost));
        decimal grandNetCogs = MoneyCalculator.RoundDecimal(grandGrossCogs - grandRestockedCost);
        decimal grandDamagedCost = MoneyCalculator.RoundDecimal(returnItemGroups.Sum(x => x.DamagedCost));

        decimal grandGrossProfit = MoneyCalculator.RoundDecimal(grandNetBeforeTax - grandNetCogs);
        decimal grandMarginPct = grandNetBeforeTax > 0m
            ? Math.Round((grandGrossProfit / grandNetBeforeTax) * 100m, 2)
            : 0m;

        decimal grandAvgOrder = totalOrders > 0
            ? MoneyCalculator.RoundDecimal(grandGrossIncTax / totalOrders)
            : 0m;
        decimal cashNet = MoneyCalculator.RoundDecimal(paymentMethodSums.FirstOrDefault(p => p.MethodId == PaymentMethodConsts.Cash)?.NetCollected ?? 0m);
        decimal bankNet = MoneyCalculator.RoundDecimal(paymentMethodSums.FirstOrDefault(p => p.MethodId == PaymentMethodConsts.BankTransfer)?.NetCollected ?? 0m);
        decimal cardNet = MoneyCalculator.RoundDecimal(paymentMethodSums.FirstOrDefault(p => p.MethodId == PaymentMethodConsts.CreditCard)?.NetCollected ?? 0m);
        decimal otherImmediate = MoneyCalculator.RoundDecimal(paymentMethodSums
            .Where(p => p.MethodId != PaymentMethodConsts.Cash
                     && p.MethodId != PaymentMethodConsts.BankTransfer
                     && p.MethodId != PaymentMethodConsts.CreditCard)
            .Sum(p => p.NetCollected));
        decimal totalImmediateCollected = MoneyCalculator.RoundDecimal(cashNet + bankNet + cardNet + otherImmediate);
        decimal netCreditSales = Math.Max(0m, MoneyCalculator.RoundDecimal(grandNetIncTax - totalImmediateCollected));

        return new SalesSummaryReportDto(
            FromDate: start,
            ToDate: toDate.Date,
            GroupBy: normalizedGroupBy,
            LocationId: locationId,
            CashierUserId: cashierUserId,
            TotalOrdersCount: totalOrders,
            TotalReturnsCount: totalReturns,
            GrossSalesBeforeTaxYER: grandGrossBeforeTax,
            TotalDiscountsYER: grandDiscounts,
            GrossSalesTaxYER: grandGrossTax,
            GrossSalesIncludingTaxYER: grandGrossIncTax,
            ReturnsBeforeTaxYER: grandRetBeforeTax,
            ReturnsTaxYER: grandRetTax,
            TotalReturnsIncludingTaxYER: grandRetIncTax,
            NetSalesBeforeTaxYER: grandNetBeforeTax,
            NetTaxYER: grandNetTax,
            NetSalesIncludingTaxYER: grandNetIncTax,
            GrossCostOfGoodsSoldYER: grandGrossCogs,
            RestockedReturnsCostYER: grandRestockedCost,
            NetCostOfGoodsSoldYER: grandNetCogs,
            DamagedReturnsCostYER: grandDamagedCost,
            GrossProfitYER: grandGrossProfit,
            ProfitMarginPercent: grandMarginPct,
            AverageOrderValueYER: grandAvgOrder,
            PaymentBreakdown: new SalesPaymentBreakdownDto(cashNet, bankNet, cardNet, netCreditSales),
            Buckets: buckets
        );
    }

    // =========================================================================
    // 2. المبيعات والأرباح حسب الصنف (مع Paging والفرز)
    // =========================================================================
    public async Task<SalesByProductReportDto> GetSalesByProductAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        int? categoryId,
        string? searchTerm,
        string sortBy,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        DateTime start = fromDate.Date;
        DateTime endExclusive = toDate.Date.AddDays(1);
        string normalizedSort = string.IsNullOrWhiteSpace(sortBy) ? "Revenue" : sortBy.Trim();

        // استخراج القسم المحدد مع كل فروعه (إن كان قسماً رئيسياً في الشجرة)
        HashSet<int>? categoryFilterIds = null;
        if (categoryId.HasValue && categoryId.Value > 0)
            categoryFilterIds = await GetCategoryAndDescendantIdsAsync(categoryId.Value, cancellationToken);

        var (items, grandNetSales, grandNetCost, grandGrossProfit) = await ComputeProductPerformanceAsync(
            start, endExclusive, locationId, categoryFilterIds, searchTerm, cancellationToken);

        int totalCount = items.Count;
        decimal overallMargin = grandNetSales > 0m ? Math.Round((grandGrossProfit / grandNetSales) * 100m, 2) : 0m;

        if (totalCount == 0)
        {
            return new SalesByProductReportDto(
                start, toDate.Date, locationId, categoryId, normalizedSort,
                0, 0m, 0m, 0m, 0m,
                new PagedResult<ProductSalesPerformanceDto>
                {
                    Items = Array.Empty<ProductSalesPerformanceDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                });
        }

        IEnumerable<ProductSalesPerformanceDto> ordered = normalizedSort.ToLowerInvariant() switch
        {
            "profit" => items.OrderByDescending(x => x.GrossProfitYER).ThenByDescending(x => x.NetSalesBeforeTaxYER),
            "quantity" => items.OrderByDescending(x => x.NetSoldBaseQuantity).ThenByDescending(x => x.NetSalesBeforeTaxYER),
            _ => items.OrderByDescending(x => x.NetSalesBeforeTaxYER).ThenByDescending(x => x.GrossProfitYER)
        };

        int maxPage = (int)Math.Ceiling((double)totalCount / pageSize);
        if (pageNumber > maxPage) pageNumber = maxPage;

        var pagedItems = ordered
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new SalesByProductReportDto(
            FromDate: start,
            ToDate: toDate.Date,
            LocationId: locationId,
            CategoryId: categoryId,
            SortBy: normalizedSort,
            TotalProductsSoldCount: totalCount,
            TotalNetSalesBeforeTaxYER: grandNetSales,
            TotalNetCostYER: grandNetCost,
            TotalGrossProfitYER: grandGrossProfit,
            OverallProfitMarginPercent: overallMargin,
            PagedItems: new PagedResult<ProductSalesPerformanceDto>
            {
                Items = pagedItems,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            }
        );
    }

    // =========================================================================
    // 3. المبيعات والأرباح حسب القسم
    // =========================================================================
    public async Task<SalesByCategoryReportDto> GetSalesByCategoryAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        string sortBy,
        CancellationToken cancellationToken = default)
    {
        DateTime start = fromDate.Date;
        DateTime endExclusive = toDate.Date.AddDays(1);
        string normalizedSort = string.IsNullOrWhiteSpace(sortBy) ? "Revenue" : sortBy.Trim();

        var (products, grandNetSales, grandNetCost, grandGrossProfit) = await ComputeProductPerformanceAsync(
            start, endExclusive, locationId, null, null, cancellationToken);

        decimal overallMargin = grandNetSales > 0m ? Math.Round((grandGrossProfit / grandNetSales) * 100m, 2) : 0m;

        var grouped = products
            .GroupBy(p => new { p.CategoryId, p.CategoryName })
            .Select(g =>
            {
                decimal grossBeforeTax = MoneyCalculator.RoundDecimal(g.Sum(x => x.GrossSalesBeforeTaxYER));
                decimal returnsBeforeTax = MoneyCalculator.RoundDecimal(g.Sum(x => x.ReturnsBeforeTaxYER));
                decimal netSales = MoneyCalculator.RoundDecimal(g.Sum(x => x.NetSalesBeforeTaxYER));
                decimal netCost = MoneyCalculator.RoundDecimal(g.Sum(x => x.NetCostYER));
                decimal profit = MoneyCalculator.RoundDecimal(netSales - netCost);
                decimal margin = netSales > 0m ? Math.Round((profit / netSales) * 100m, 2) : 0m;
                decimal share = grandNetSales > 0m ? Math.Round((netSales / grandNetSales) * 100m, 2) : 0m;

                return new CategorySalesPerformanceDto(
                    CategoryId: g.Key.CategoryId,
                    CategoryName: g.Key.CategoryName,
                    DistinctProductsSoldCount: g.Count(),
                    NetSoldBaseQuantity: Math.Round(g.Sum(x => x.NetSoldBaseQuantity), 3),
                    GrossSalesBeforeTaxYER: grossBeforeTax,
                    ReturnsBeforeTaxYER: returnsBeforeTax,
                    NetSalesBeforeTaxYER: netSales,
                    NetCostYER: netCost,
                    GrossProfitYER: profit,
                    ProfitMarginPercent: margin,
                    SalesSharePercent: share
                );
            });

        var sortedCategories = (normalizedSort.ToLowerInvariant() switch
        {
            "profit" => grouped.OrderByDescending(c => c.GrossProfitYER).ThenByDescending(c => c.NetSalesBeforeTaxYER),
            "quantity" => grouped.OrderByDescending(c => c.NetSoldBaseQuantity).ThenByDescending(c => c.NetSalesBeforeTaxYER),
            _ => grouped.OrderByDescending(c => c.NetSalesBeforeTaxYER).ThenByDescending(c => c.GrossProfitYER)
        }).ToList();

        return new SalesByCategoryReportDto(
            FromDate: start,
            ToDate: toDate.Date,
            LocationId: locationId,
            SortBy: normalizedSort,
            TotalNetSalesBeforeTaxYER: grandNetSales,
            TotalNetCostYER: grandNetCost,
            TotalGrossProfitYER: grandGrossProfit,
            OverallProfitMarginPercent: overallMargin,
            Categories: sortedCategories
        );
    }

    // =========================================================================
    // 4. قائمة الدخل المبسطة (Profit & Loss / Income Statement)
    // =========================================================================
    public async Task<ProfitAndLossReportDto> GetProfitAndLossAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        CancellationToken cancellationToken = default)
    {
        DateTime start = fromDate.Date;
        DateTime endExclusive = toDate.Date.AddDays(1);

        // 1) المبيعات الإجمالية وتكلفتها وضريبتها
        var ordersQuery = _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.IsActive && o.OrderDate >= start && o.OrderDate < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            ordersQuery = ordersQuery.Where(o => o.Period.Register.LocationId == locationId.Value);

        var salesAgg = await ordersQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                GrossIncTax = g.Sum(o => o.TotalAmountYer),
                GrossTax = g.Sum(o => o.TaxAmount),
                SalesCost = g.Sum(o => o.TotalCostYER)
            })
            .FirstOrDefaultAsync(cancellationToken);

        decimal grossSalesIncTax = MoneyCalculator.RoundDecimal(salesAgg?.GrossIncTax ?? 0m);
        decimal grossSalesTax = MoneyCalculator.RoundDecimal(salesAgg?.GrossTax ?? 0m);
        decimal grossSalesBeforeTax = MoneyCalculator.RoundDecimal(grossSalesIncTax - grossSalesTax);
        decimal salesCostYER = MoneyCalculator.RoundDecimal(salesAgg?.SalesCost ?? 0m);

        // 2) المرتجعات (إجمالي الاسترداد + الضريبة المستردة + تكلفة السليم والتالف مفصولين)
        var returnsHeadQuery = _dbContext.OrderReturns
            .AsNoTracking()
            .Where(r => r.IsActive && r.ReturnDate >= start && r.ReturnDate < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            returnsHeadQuery = returnsHeadQuery.Where(r => r.Period.Register.LocationId == locationId.Value);

        decimal totalReturnsIncTax = MoneyCalculator.RoundDecimal(
            await returnsHeadQuery.SumAsync(r => (decimal?)r.TotalRefundAmount, cancellationToken) ?? 0m);

        var returnItemsQuery = _dbContext.OrderReturnItems
            .AsNoTracking()
            .Where(ri => ri.IsActive && ri.Return.IsActive
                      && ri.Return.ReturnDate >= start && ri.Return.ReturnDate < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            returnItemsQuery = returnItemsQuery.Where(ri => ri.Return.Period.Register.LocationId == locationId.Value);

        var returnItemsAgg = await returnItemsQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                ReturnedTax = g.Sum(ri => ri.OrderDetail.Quantity > 0m
                    ? ri.OrderDetail.TaxAmountYer * (ri.QuantityReturned / ri.OrderDetail.Quantity)
                    : 0m),

                RestockedCost = g.Sum(ri =>
                    (ri.QuantityReturned - ri.DamagedQuantity) * ri.OrderDetail.UnitCostSnapshot),

                DamagedCost = g.Sum(ri =>
                    ri.DamagedQuantity * ri.OrderDetail.UnitCostSnapshot)
            })
            .FirstOrDefaultAsync(cancellationToken);

        decimal returnsTax = MoneyCalculator.RoundDecimal(returnItemsAgg?.ReturnedTax ?? 0m);
        decimal salesReturnsBeforeTax = MoneyCalculator.RoundDecimal(totalReturnsIncTax - returnsTax);

        decimal restockedReturnsCost = MoneyCalculator.RoundDecimal(returnItemsAgg?.RestockedCost ?? 0m);
        decimal damagedReturnsLoss = MoneyCalculator.RoundDecimal(returnItemsAgg?.DamagedCost ?? 0m);

        decimal returnedItemsTotalCost = MoneyCalculator.RoundDecimal(
            restockedReturnsCost + damagedReturnsLoss);

        decimal netRevenueYER = MoneyCalculator.RoundDecimal(grossSalesBeforeTax - salesReturnsBeforeTax);
        decimal netTaxLiabilityYER = MoneyCalculator.RoundDecimal(grossSalesTax - returnsTax);
        decimal operatingCogsYER = MoneyCalculator.RoundDecimal(salesCostYER - returnedItemsTotalCost);
        decimal grossProfitYER = MoneyCalculator.RoundDecimal(netRevenueYER - operatingCogsYER);
        decimal grossMarginPct = netRevenueYER > 0m ? Math.Round((grossProfitYER / netRevenueYER) * 100m, 2) : 0m;

        // 3) المصروفات التشغيلية مجمّعة حسب فئة المصروف (Join مباشر لتجنب أي اعتماد على اسم Navigation Property)
        var expensesQuery = _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive
                      && !ct.IsIncome
                      && ct.TransactionType == TransactionTypes.Expense
                      && ct.ExpenseCategoryId.HasValue
                      && ct.TransactionDate >= start && ct.TransactionDate < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            expensesQuery = expensesQuery.Where(ct => ct.Period != null && ct.Period.Register.LocationId == locationId.Value);

        var rawExpenses = await expensesQuery
            .Join(
                _dbContext.ExpenseCategories.AsNoTracking(),
                ct => ct.ExpenseCategoryId!.Value,
                ec => ec.ExpenseCategoryId,
                (ct, ec) => new { ec.ExpenseCategoryId, ec.Name, ct.AmountYer })
            .GroupBy(x => new { x.ExpenseCategoryId, x.Name })
            .Select(g => new
            {
                g.Key.ExpenseCategoryId,
                g.Key.Name,
                Count = g.Count(),
                TotalYER = g.Sum(x => x.AmountYer)
            })
            .OrderByDescending(x => x.TotalYER)
            .ToListAsync(cancellationToken);

        decimal totalExpensesYER = MoneyCalculator.RoundDecimal(rawExpenses.Sum(x => x.TotalYER));
        var expenseBreakdown = rawExpenses
            .Select(x =>
            {
                decimal rounded = MoneyCalculator.RoundDecimal(x.TotalYER);
                decimal share = totalExpensesYER > 0m ? Math.Round((rounded / totalExpensesYER) * 100m, 2) : 0m;
                return new ExpenseBreakdownItemDto(x.ExpenseCategoryId, x.Name, x.Count, rounded, share);
            })
            .ToList();

        // 4) التسويات الجردية (مقوّمة بالتكلفة التاريخية من ProductPriceHistory بتاريخ الحركة!)
        var adjustmentsQuery = _dbContext.InventoryLogs
            .AsNoTracking()
            .Where(l => l.IsActive
                     && l.LogDate >= start && l.LogDate < endExclusive
                     && l.OrderId == null
                     && l.ReturnId == null
                     && l.PurchaseInvoiceId == null
                     && l.PurchaseReturnId == null
                     && l.TransferId == null);

        if (locationId.HasValue && locationId.Value > 0)
            adjustmentsQuery = adjustmentsQuery.Where(l => l.LocationId == locationId.Value);

        var adjustmentLogs = await adjustmentsQuery
            .Select(l => new
            {
                l.Unit.ProductId,
                l.ChangeQuantity, // بالحبات الأساسية
                l.LogDate
            })
            .ToListAsync(cancellationToken);

        decimal negAdjLossYER = 0m;
        decimal posAdjGainYER = 0m;

        if (adjustmentLogs.Count > 0)
        {
            var adjProductIds = adjustmentLogs.Select(a => a.ProductId).Distinct().ToList();

            var basePriceHistories = await _dbContext.ProductPriceHistories
                .AsNoTracking()
                .Where(ph => ph.IsActive == true
                          && ph.Unit.PiecesPerUnit == 1m
                          && adjProductIds.Contains(ph.Unit.ProductId))
                .Select(ph => new
                {
                    ph.Unit.ProductId,
                    ph.EffectiveCost,
                    ph.ChangeDate,
                    ph.EndDate,
                    ph.IsCurrent
                })
                .ToListAsync(cancellationToken);

            var historiesByProduct = basePriceHistories
                .GroupBy(h => h.ProductId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ChangeDate).ToList());

            foreach (var adj in adjustmentLogs)
            {
                decimal unitBaseCost = 0m;
                if (historiesByProduct.TryGetValue(adj.ProductId, out var histList))
                {
                    var historical = histList.FirstOrDefault(h =>
                        h.ChangeDate <= adj.LogDate && (h.EndDate == null || h.EndDate >= adj.LogDate))
                        ?? histList.FirstOrDefault(h => h.IsCurrent)
                        ?? histList.FirstOrDefault();

                    unitBaseCost = historical?.EffectiveCost ?? 0m;
                }

                decimal valueYER = MoneyCalculator.RoundDecimal(Math.Abs(adj.ChangeQuantity) * unitBaseCost);
                if (adj.ChangeQuantity < 0m)
                    negAdjLossYER = MoneyCalculator.RoundDecimal(negAdjLossYER + valueYER);
                else if (adj.ChangeQuantity > 0m)
                    posAdjGainYER = MoneyCalculator.RoundDecimal(posAdjGainYER + valueYER);
            }
        }

        // 5) صافي فروقات الورديات المغلقة خلال الفترة (DifferenceYER: سالب = عجز، موجب = زيادة)
        var closedPeriodsQuery = _dbContext.Periods
            .AsNoTracking()
            .Where(p => p.IsActive && p.IsClosed
                     && p.ClosedAt.HasValue
                     && p.ClosedAt.Value >= start && p.ClosedAt.Value < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            closedPeriodsQuery = closedPeriodsQuery.Where(p => p.Register.LocationId == locationId.Value);

        decimal periodVarianceNetYER = MoneyCalculator.RoundDecimal(
            await closedPeriodsQuery.SumAsync(p => p.DifferenceYer ?? 0m, cancellationToken));

        // 6) صافي الربح النهائي
        decimal netProfitYER = MoneyCalculator.RoundDecimal(
            grossProfitYER
            - totalExpensesYER
            - damagedReturnsLoss
            - negAdjLossYER
            + posAdjGainYER
            + periodVarianceNetYER);

        decimal netMarginPct = netRevenueYER > 0m ? Math.Round((netProfitYER / netRevenueYER) * 100m, 2) : 0m;

        return new ProfitAndLossReportDto(
            FromDate: start,
            ToDate: toDate.Date,
            LocationId: locationId,
            GrossSalesBeforeTaxYER: grossSalesBeforeTax,
            SalesReturnsBeforeTaxYER: salesReturnsBeforeTax,
            NetRevenueYER: netRevenueYER,
            NetTaxLiabilityYER: netTaxLiabilityYER,
            SalesCostYER: salesCostYER,
            ReturnedItemsTotalCostYER: returnedItemsTotalCost,
            OperatingCostOfGoodsSoldYER: operatingCogsYER,
            GrossProfitYER: grossProfitYER,
            GrossMarginPercent: grossMarginPct,
            TotalOperatingExpensesYER: totalExpensesYER,
            ExpenseBreakdown: expenseBreakdown,
            DamagedReturnsLossYER: damagedReturnsLoss,
            InventoryNegativeAdjustmentsLossYER: negAdjLossYER,
            InventoryPositiveAdjustmentsGainYER: posAdjGainYER,
            PeriodCashVarianceNetYER: periodVarianceNetYER,
            NetProfitYER: netProfitYER,
            NetProfitMarginPercent: netMarginPct
        );
    }

    #region Private Helpers

    private async Task<(List<ProductSalesPerformanceDto> Items, decimal GrandNetSales, decimal GrandNetCost, decimal GrandGrossProfit)>
        ComputeProductPerformanceAsync(
            DateTime start,
            DateTime endExclusive,
            int? locationId,
            HashSet<int>? categoryFilterIds,
            string? searchTerm,
            CancellationToken cancellationToken)
    {
        var salesQuery = _dbContext.OrderDetails
            .AsNoTracking()
            .Where(d => d.IsActive && d.Order.IsActive
                     && d.Order.OrderDate >= start && d.Order.OrderDate < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            salesQuery = salesQuery.Where(d => d.Order.Period.Register.LocationId == locationId.Value);

        if (categoryFilterIds != null)
            salesQuery = salesQuery.Where(d => categoryFilterIds.Contains(d.Unit.Product.CategoryId));

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string term = searchTerm.Trim();
            salesQuery = salesQuery.Where(d => d.Unit.Product.Name.Contains(term));
        }

        var soldByProduct = await salesQuery
            .GroupBy(d => new
            {
                d.Unit.ProductId,
                ProductName = d.Unit.Product.Name,
                d.Unit.Product.CategoryId,
                CategoryName = d.Unit.Product.Category!.Name
            })
            .Select(g => new
            {
                g.Key.ProductId,
                g.Key.ProductName,
                g.Key.CategoryId,
                g.Key.CategoryName,
                SoldBaseQty = g.Sum(d => d.Quantity * d.PiecesPerUnitSnapshot),
                FreeBaseQty = g.Sum(d => d.IsFreeItem ? d.Quantity * d.PiecesPerUnitSnapshot : 0m),
                GrossSalesBeforeTax = g.Sum(d => d.SubTotalBaseYer - d.TaxAmountYer),
                Discounts = g.Sum(d => d.DiscountAmount),
                GrossCost = g.Sum(d => d.Quantity * d.UnitCostSnapshot)
            })
            .ToListAsync(cancellationToken);

        var returnsQuery = _dbContext.OrderReturnItems
            .AsNoTracking()
            .Where(ri => ri.IsActive && ri.Return.IsActive
                      && ri.Return.ReturnDate >= start && ri.Return.ReturnDate < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            returnsQuery = returnsQuery.Where(ri => ri.Return.Period.Register.LocationId == locationId.Value);

        if (categoryFilterIds != null)
            returnsQuery = returnsQuery.Where(ri => categoryFilterIds.Contains(ri.OrderDetail.Unit.Product.CategoryId));

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string term = searchTerm.Trim();
            returnsQuery = returnsQuery.Where(ri => ri.OrderDetail.Unit.Product.Name.Contains(term));
        }

        var returnedByProduct = await returnsQuery
            .GroupBy(ri => new
            {
                ri.OrderDetail.Unit.ProductId,
                ProductName = ri.OrderDetail.Unit.Product.Name,
                ri.OrderDetail.Unit.Product.CategoryId,
                CategoryName = ri.OrderDetail.Unit.Product.Category!.Name
            })
            .Select(g => new
            {
                g.Key.ProductId,
                g.Key.ProductName,
                g.Key.CategoryId,
                g.Key.CategoryName,
                ReturnedGoodBaseQty = g.Sum(ri => (ri.QuantityReturned - ri.DamagedQuantity) * ri.OrderDetail.PiecesPerUnitSnapshot),
                ReturnedDamagedBaseQty = g.Sum(ri => ri.DamagedQuantity * ri.OrderDetail.PiecesPerUnitSnapshot),
                ReturnsBeforeTax = g.Sum(ri => ri.SubTotalRefundYer - (ri.OrderDetail.Quantity > 0m
                    ? ri.OrderDetail.TaxAmountYer * (ri.QuantityReturned / ri.OrderDetail.Quantity)
                    : 0m)),
                RestockedCost = g.Sum(ri => (ri.QuantityReturned - ri.DamagedQuantity) * ri.OrderDetail.UnitCostSnapshot)
            })
            .ToListAsync(cancellationToken);

        var soldMap = soldByProduct.ToDictionary(x => x.ProductId);
        var retMap = returnedByProduct.ToDictionary(x => x.ProductId);

        var allProductIds = soldMap.Keys.Union(retMap.Keys).ToList();

        var prelim = new List<(
            int ProductId, string ProductName, int CategoryId, string CategoryName,
            decimal SoldQty, decimal FreeQty, decimal RetGoodQty, decimal RetDamagedQty, decimal NetQty,
            decimal GrossBeforeTax, decimal Discounts, decimal RetBeforeTax, decimal NetSales,
            decimal NetCost, decimal Profit)>(allProductIds.Count);

        foreach (int pid in allProductIds)
        {
            soldMap.TryGetValue(pid, out var s);
            retMap.TryGetValue(pid, out var r);

            string pName = s?.ProductName ?? r!.ProductName;
            int catId = s?.CategoryId ?? r!.CategoryId;
            string catName = s?.CategoryName ?? r!.CategoryName;

            decimal soldQty = Math.Round(s?.SoldBaseQty ?? 0m, 3);
            decimal freeQty = Math.Round(s?.FreeBaseQty ?? 0m, 3);
            decimal retGoodQty = Math.Round(r?.ReturnedGoodBaseQty ?? 0m, 3);
            decimal retDamagedQty = Math.Round(r?.ReturnedDamagedBaseQty ?? 0m, 3);
            decimal netQty = Math.Round(soldQty - retGoodQty - retDamagedQty, 3);

            decimal grossBeforeTax = MoneyCalculator.RoundDecimal(s?.GrossSalesBeforeTax ?? 0m);
            decimal discounts = MoneyCalculator.RoundDecimal(s?.Discounts ?? 0m);
            decimal retBeforeTax = MoneyCalculator.RoundDecimal(r?.ReturnsBeforeTax ?? 0m);
            decimal netSales = MoneyCalculator.RoundDecimal(grossBeforeTax - retBeforeTax);

            decimal grossCost = MoneyCalculator.RoundDecimal(s?.GrossCost ?? 0m);
            decimal restockedCost = MoneyCalculator.RoundDecimal(r?.RestockedCost ?? 0m);
            decimal netCost = MoneyCalculator.RoundDecimal(grossCost - restockedCost);
            decimal profit = MoneyCalculator.RoundDecimal(netSales - netCost);

            prelim.Add((pid, pName, catId, catName, soldQty, freeQty, retGoodQty, retDamagedQty, netQty,
                grossBeforeTax, discounts, retBeforeTax, netSales, netCost, profit));
        }

        decimal grandNetSales = MoneyCalculator.RoundDecimal(prelim.Sum(x => x.NetSales));
        decimal grandNetCost = MoneyCalculator.RoundDecimal(prelim.Sum(x => x.NetCost));
        decimal grandGrossProfit = MoneyCalculator.RoundDecimal(grandNetSales - grandNetCost);

        var finalItems = prelim.Select(x =>
        {
            decimal marginPct = x.NetSales > 0m ? Math.Round((x.Profit / x.NetSales) * 100m, 2) : 0m;
            decimal sharePct = grandNetSales > 0m ? Math.Round((x.NetSales / grandNetSales) * 100m, 2) : 0m;

            return new ProductSalesPerformanceDto(
                x.ProductId, x.ProductName, x.CategoryId, x.CategoryName,
                x.SoldQty, x.FreeQty, x.RetGoodQty, x.RetDamagedQty, x.NetQty,
                x.GrossBeforeTax, x.Discounts, x.RetBeforeTax, x.NetSales,
                x.NetCost, x.Profit, marginPct, sharePct);
        }).ToList();

        return (finalItems, grandNetSales, grandNetCost, grandGrossProfit);
    }

    private async Task<HashSet<int>> GetCategoryAndDescendantIdsAsync(int rootCategoryId, CancellationToken cancellationToken)
    {
        var allCategories = await _dbContext.Categories
            .AsNoTracking()
            .Select(c => new { c.CategoryId, c.ParentCategoryId })
            .ToListAsync(cancellationToken);

        var childrenByParent = allCategories
            .Where(c => c.ParentCategoryId.HasValue)
            .GroupBy(c => c.ParentCategoryId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(x => x.CategoryId).ToList());

        var result = new HashSet<int> { rootCategoryId };
        var queue = new Queue<int>();
        queue.Enqueue(rootCategoryId);

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            if (!childrenByParent.TryGetValue(current, out var children)) continue;

            foreach (int child in children)
            {
                if (result.Add(child))
                    queue.Enqueue(child);
            }
        }

        return result;
    }

    // =========================================================================
    // 5. كشف حساب عميل تفصيلي (مطابق 100% لـ View_CustomerFullDetails)
    // =========================================================================
    public async Task<CustomerStatementReportDto?> GetCustomerStatementAsync(
        int customerId,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken cancellationToken = default)
    {
        var customer = await _dbContext.Customers
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId)
            .Select(c => new { c.CustomerId, c.Name, c.Phone, c.CreditLimit })
            .FirstOrDefaultAsync(cancellationToken);

        if (customer == null)
            return null;

        DateTime start = fromDate.Date;
        DateTime endExclusive = toDate.Date.AddDays(1);

        // أ) الرصيد الافتتاحي قبل FromDate (نفس المصادر الخمسة في View_CustomerFullDetails)
        decimal openBalBefore = await _dbContext.OpeningBalances
            .AsNoTracking()
            .Where(ob => ob.IsActive && ob.CustomerId == customerId && ob.CreatedAt < start)
            .SumAsync(ob => (decimal?)ob.Amount, cancellationToken) ?? 0m;

        decimal salesBefore = await _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.IsActive && o.CustomerId == customerId && o.OrderDate < start)
            .SumAsync(o => (decimal?)o.TotalAmountYer, cancellationToken) ?? 0m;

        decimal returnsBefore = await _dbContext.OrderReturns
            .AsNoTracking()
            .Where(r => r.IsActive && r.Order.IsActive && r.Order.CustomerId == customerId && r.ReturnDate < start)
            .SumAsync(r => (decimal?)r.TotalRefundAmount, cancellationToken) ?? 0m;

        decimal cashInBefore = await _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.In
                      && ct.TransactionDate < start
                      && (ct.CustomerId == customerId
                          || (ct.CustomerId == null && ct.Order != null && ct.Order.IsActive && ct.Order.CustomerId == customerId)
                          || (ct.CustomerId == null && (ct.Order == null || !ct.Order.IsActive)
                              && ct.PaymentBatch != null && ct.PaymentBatch.IsActive && ct.PaymentBatch.CustomerID == customerId)))
            .SumAsync(ct => (decimal?)ct.AmountYer, cancellationToken) ?? 0m;

        decimal cashOutBefore = await _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && !ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.Out
                      && ct.TransactionDate < start
                      && (ct.CustomerId == customerId
                          || (ct.CustomerId == null && ct.Order != null && ct.Order.IsActive && ct.Order.CustomerId == customerId)
                          || (ct.CustomerId == null && (ct.Order == null || !ct.Order.IsActive)
                              && ct.OrderReturn != null && ct.OrderReturn.IsActive && ct.OrderReturn.Order.IsActive
                              && ct.OrderReturn.Order.CustomerId == customerId)
                          || (ct.CustomerId == null && (ct.Order == null || !ct.Order.IsActive)
                              && (ct.OrderReturn == null || !ct.OrderReturn.IsActive)
                              && ct.PaymentBatch != null && ct.PaymentBatch.IsActive && ct.PaymentBatch.CustomerID == customerId)))
            .SumAsync(ct => (decimal?)ct.AmountYer, cancellationToken) ?? 0m;

        decimal openingBeforePeriod = MoneyCalculator.RoundDecimal(
            openBalBefore + salesBefore - returnsBefore - cashInBefore + cashOutBefore);

        // ب) حركات الفترة [start .. endExclusive)
        var rawLines = new List<(DateTime Date, int SortOrder, int DocId, string Type, string RefNo, string Desc, decimal Debit, decimal Credit)>();

        var periodOpenings = await _dbContext.OpeningBalances
            .AsNoTracking()
            .Where(ob => ob.IsActive && ob.CustomerId == customerId && ob.CreatedAt >= start && ob.CreatedAt < endExclusive)
            .Select(ob => new { ob.BalanceId, ob.CreatedAt, ob.Amount })
            .ToListAsync(cancellationToken);

        foreach (var ob in periodOpenings)
            rawLines.Add((ob.CreatedAt, 0, ob.BalanceId, "OPENING_BALANCE", $"OB-{ob.BalanceId}", "رصيد افتتاحي للعميل", MoneyCalculator.RoundDecimal(ob.Amount), 0m));

        var periodOrders = await _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.IsActive && o.CustomerId == customerId && o.OrderDate >= start && o.OrderDate < endExclusive)
            .Select(o => new { o.OrderId, o.OrderDate, o.ReceiptNumber, o.TotalAmountYer, o.Notes })
            .ToListAsync(cancellationToken);

        foreach (var o in periodOrders)
            rawLines.Add((o.OrderDate, 1, o.OrderId, "SALE_ORDER", o.ReceiptNumber, string.IsNullOrWhiteSpace(o.Notes) ? $"فاتورة مبيعات رقم {o.ReceiptNumber}" : o.Notes, MoneyCalculator.RoundDecimal(o.TotalAmountYer), 0m));

        var periodReturns = await _dbContext.OrderReturns
            .AsNoTracking()
            .Where(r => r.IsActive && r.Order.IsActive && r.Order.CustomerId == customerId && r.ReturnDate >= start && r.ReturnDate < endExclusive)
            .Select(r => new { r.ReturnId, r.ReturnDate, r.ReturnNumber, r.TotalRefundAmount, r.Notes })
            .ToListAsync(cancellationToken);

        foreach (var r in periodReturns)
            rawLines.Add((r.ReturnDate, 2, r.ReturnId, "ORDER_RETURN", r.ReturnNumber, string.IsNullOrWhiteSpace(r.Notes) ? $"مرتجع مبيعات رقم {r.ReturnNumber}" : r.Notes, 0m, MoneyCalculator.RoundDecimal(r.TotalRefundAmount)));

        var periodCashIn = await _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.In
                      && ct.TransactionDate >= start && ct.TransactionDate < endExclusive
                      && (ct.CustomerId == customerId
                          || (ct.CustomerId == null && ct.Order != null && ct.Order.IsActive && ct.Order.CustomerId == customerId)
                          || (ct.CustomerId == null && (ct.Order == null || !ct.Order.IsActive)
                              && ct.PaymentBatch != null && ct.PaymentBatch.IsActive && ct.PaymentBatch.CustomerID == customerId)))
            .Select(ct => new { ct.TransactionId, ct.TransactionDate, ct.TransactionType, ct.AmountYer, ct.ReferenceNumber, ct.PaymentBatchId, ct.Notes })
            .ToListAsync(cancellationToken);

        foreach (var ct in periodCashIn)
        {
            string refNo = !string.IsNullOrWhiteSpace(ct.ReferenceNumber) ? ct.ReferenceNumber
                : ct.PaymentBatchId.HasValue ? $"REC-{ct.PaymentBatchId.Value}" : $"TX-{ct.TransactionId}";
            rawLines.Add((ct.TransactionDate, 3, ct.TransactionId, ct.TransactionType, refNo,
                string.IsNullOrWhiteSpace(ct.Notes) ? "سند قبض من العميل" : ct.Notes, 0m, MoneyCalculator.RoundDecimal(ct.AmountYer)));
        }

        var periodCashOut = await _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && !ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.Out
                      && ct.TransactionDate >= start && ct.TransactionDate < endExclusive
                      && (ct.CustomerId == customerId
                          || (ct.CustomerId == null && ct.Order != null && ct.Order.IsActive && ct.Order.CustomerId == customerId)
                          || (ct.CustomerId == null && (ct.Order == null || !ct.Order.IsActive)
                              && ct.OrderReturn != null && ct.OrderReturn.IsActive && ct.OrderReturn.Order.IsActive
                              && ct.OrderReturn.Order.CustomerId == customerId)
                          || (ct.CustomerId == null && (ct.Order == null || !ct.Order.IsActive)
                              && (ct.OrderReturn == null || !ct.OrderReturn.IsActive)
                              && ct.PaymentBatch != null && ct.PaymentBatch.IsActive && ct.PaymentBatch.CustomerID == customerId)))
            .Select(ct => new { ct.TransactionId, ct.TransactionDate, ct.TransactionType, ct.AmountYer, ct.ReferenceNumber, ct.Notes })
            .ToListAsync(cancellationToken);

        foreach (var ct in periodCashOut)
        {
            string refNo = !string.IsNullOrWhiteSpace(ct.ReferenceNumber) ? ct.ReferenceNumber : $"TX-{ct.TransactionId}";
            rawLines.Add((ct.TransactionDate, 4, ct.TransactionId, ct.TransactionType, refNo,
                string.IsNullOrWhiteSpace(ct.Notes) ? "صرف/رد نقدي للعميل" : ct.Notes, MoneyCalculator.RoundDecimal(ct.AmountYer), 0m));
        }

        // ج) الترتيب الزمني وحساب الرصيد التراكمي
        decimal running = openingBeforePeriod;
        decimal totalDebit = 0m;
        decimal totalCredit = 0m;
        var finalLines = new List<CustomerStatementLineDto>(rawLines.Count);

        foreach (var row in rawLines.OrderBy(x => x.Date).ThenBy(x => x.SortOrder).ThenBy(x => x.DocId))
        {
            totalDebit = MoneyCalculator.RoundDecimal(totalDebit + row.Debit);
            totalCredit = MoneyCalculator.RoundDecimal(totalCredit + row.Credit);
            running = MoneyCalculator.RoundDecimal(running + row.Debit - row.Credit);

            finalLines.Add(new CustomerStatementLineDto(
                row.Date, row.Type, row.DocId, row.RefNo, row.Desc, row.Debit, row.Credit, running));
        }

        return new CustomerStatementReportDto(
            CustomerId: customer.CustomerId,
            CustomerName: customer.Name,
            Phone: customer.Phone,
            CreditLimit: customer.CreditLimit,
            FromDate: start,
            ToDate: toDate.Date,
            OpeningBalanceBeforePeriodYER: openingBeforePeriod,
            TotalDebitYER: totalDebit,
            TotalCreditYER: totalCredit,
            ClosingBalanceYER: running,
            Lines: finalLines
        );
    }

    // =========================================================================
    // 6. كشف حساب مورد تفصيلي متعدد العملات (مطابق 100% لـ View_SupplierFullDetails)
    // =========================================================================
    public async Task<SupplierStatementReportDto?> GetSupplierStatementAsync(
        int supplierId,
        int? currencyId,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken cancellationToken = default)
    {
        var supplier = await _dbContext.Suppliers
            .AsNoTracking()
            .Where(s => s.SupplierId == supplierId)
            .Select(s => new { s.SupplierId, s.Name, s.Phone, s.DefaultCurrencyId })
            .FirstOrDefaultAsync(cancellationToken);

        if (supplier == null)
            return null;

        int targetCurrencyId = currencyId ?? supplier.DefaultCurrencyId;
        var currency = await _dbContext.Currencies
            .AsNoTracking()
            .Where(c => c.CurrencyId == targetCurrencyId)
            .Select(c => new { c.CurrencyId, c.CurrencyCode })
            .FirstOrDefaultAsync(cancellationToken);

        if (currency == null)
            return null;

        DateTime start = fromDate.Date;
        DateTime endExclusive = toDate.Date.AddDays(1);

        // أ) الرصيد الافتتاحي قبل FromDate (بعملة المورد الأصلية)
        decimal openBalBefore = await _dbContext.OpeningBalances
            .AsNoTracking()
            .Where(ob => ob.IsActive && ob.SupplierId == supplierId && ob.CurrencyId == targetCurrencyId && ob.CreatedAt < start)
            .SumAsync(ob => (decimal?)ob.Amount, cancellationToken) ?? 0m;

        decimal purchasesBefore = await _dbContext.PurchaseInvoices
            .AsNoTracking()
            .Where(pi => pi.IsActive && pi.SupplierId == supplierId && pi.CurrencyId == targetCurrencyId && pi.InvoiceDate < start)
            .SumAsync(pi => (decimal?)pi.TotalAmount, cancellationToken) ?? 0m;

        decimal returnsBefore = await _dbContext.PurchaseReturns
            .AsNoTracking()
            .Where(pr => pr.IsActive && pr.SupplierId == supplierId && pr.CurrencyId == targetCurrencyId && pr.ReturnDate < start)
            .SumAsync(pr => (decimal?)pr.TotalCreditAmount, cancellationToken) ?? 0m;

        decimal cashOutBefore = await _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && !ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.Out
                      && ct.CurrencyId == targetCurrencyId && ct.TransactionDate < start
                      && (ct.SupplierId == supplierId
                          || (ct.SupplierId == null && ct.PurchaseInvoice != null && ct.PurchaseInvoice.IsActive && ct.PurchaseInvoice.SupplierId == supplierId)
                          || (ct.SupplierId == null && (ct.PurchaseInvoice == null || !ct.PurchaseInvoice.IsActive)
                              && ct.PaymentBatch != null && ct.PaymentBatch.IsActive && ct.PaymentBatch.SupplierId == supplierId)))
            .SumAsync(ct => (decimal?)ct.OriginalAmount, cancellationToken) ?? 0m;

        decimal cashInBefore = await _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.In
                      && ct.CurrencyId == targetCurrencyId && ct.TransactionDate < start
                      && (ct.SupplierId == supplierId
                          || (ct.SupplierId == null && ct.PurchaseInvoice != null && ct.PurchaseInvoice.IsActive && ct.PurchaseInvoice.SupplierId == supplierId)
                          || (ct.SupplierId == null && (ct.PurchaseInvoice == null || !ct.PurchaseInvoice.IsActive)
                              && ct.PurchaseReturn != null && ct.PurchaseReturn.IsActive && ct.PurchaseReturn.SupplierId == supplierId)
                          || (ct.SupplierId == null && (ct.PurchaseInvoice == null || !ct.PurchaseInvoice.IsActive)
                              && (ct.PurchaseReturn == null || !ct.PurchaseReturn.IsActive)
                              && ct.PaymentBatch != null && ct.PaymentBatch.IsActive && ct.PaymentBatch.SupplierId == supplierId)))
            .SumAsync(ct => (decimal?)ct.OriginalAmount, cancellationToken) ?? 0m;

        decimal openingBeforePeriod = MoneyCalculator.RoundDecimal(
            openBalBefore + purchasesBefore - returnsBefore - cashOutBefore + cashInBefore);

        // ب) حركات الفترة [start .. endExclusive)
        var rawLines = new List<(DateTime Date, int SortOrder, int DocId, string Type, string RefNo, string Desc, decimal Credit, decimal Debit)>();

        var periodOpenings = await _dbContext.OpeningBalances
            .AsNoTracking()
            .Where(ob => ob.IsActive && ob.SupplierId == supplierId && ob.CurrencyId == targetCurrencyId && ob.CreatedAt >= start && ob.CreatedAt < endExclusive)
            .Select(ob => new { ob.BalanceId, ob.CreatedAt, ob.Amount })
            .ToListAsync(cancellationToken);

        foreach (var ob in periodOpenings)
            rawLines.Add((ob.CreatedAt, 0, ob.BalanceId, "OPENING_BALANCE", $"OB-{ob.BalanceId}", "رصيد افتتاحي للمورد", MoneyCalculator.RoundDecimal(ob.Amount), 0m));

        var periodInvoices = await _dbContext.PurchaseInvoices
            .AsNoTracking()
            .Where(pi => pi.IsActive && pi.SupplierId == supplierId && pi.CurrencyId == targetCurrencyId && pi.InvoiceDate >= start && pi.InvoiceDate < endExclusive)
            .Select(pi => new { pi.InvoiceId, pi.InvoiceDate, pi.InvoiceNumber, pi.SupplierInvoiceNo, pi.TotalAmount, pi.Notes })
            .ToListAsync(cancellationToken);

        foreach (var pi in periodInvoices)
        {
            string desc = string.IsNullOrWhiteSpace(pi.Notes)
                ? (string.IsNullOrWhiteSpace(pi.SupplierInvoiceNo) ? $"فاتورة مشتريات رقم {pi.InvoiceNumber}" : $"فاتورة مشتريات {pi.InvoiceNumber} (فاتورة المورد: {pi.SupplierInvoiceNo})")
                : pi.Notes;
            rawLines.Add((pi.InvoiceDate, 1, pi.InvoiceId, "PURCHASE_INVOICE", pi.InvoiceNumber, desc, MoneyCalculator.RoundDecimal(pi.TotalAmount), 0m));
        }

        var periodReturns = await _dbContext.PurchaseReturns
            .AsNoTracking()
            .Where(pr => pr.IsActive && pr.SupplierId == supplierId && pr.CurrencyId == targetCurrencyId && pr.ReturnDate >= start && pr.ReturnDate < endExclusive)
            .Select(pr => new { pr.PurchaseReturnId, pr.ReturnDate, pr.ReturnNumber, pr.TotalCreditAmount, pr.Notes })
            .ToListAsync(cancellationToken);

        foreach (var pr in periodReturns)
            rawLines.Add((pr.ReturnDate, 2, pr.PurchaseReturnId, "PURCHASE_RETURN", pr.ReturnNumber,
                string.IsNullOrWhiteSpace(pr.Notes) ? $"مرتجع مشتريات رقم {pr.ReturnNumber}" : pr.Notes, 0m, MoneyCalculator.RoundDecimal(pr.TotalCreditAmount)));

        var periodCashOut = await _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && !ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.Out
                      && ct.CurrencyId == targetCurrencyId && ct.TransactionDate >= start && ct.TransactionDate < endExclusive
                      && (ct.SupplierId == supplierId
                          || (ct.SupplierId == null && ct.PurchaseInvoice != null && ct.PurchaseInvoice.IsActive && ct.PurchaseInvoice.SupplierId == supplierId)
                          || (ct.SupplierId == null && (ct.PurchaseInvoice == null || !ct.PurchaseInvoice.IsActive)
                              && ct.PaymentBatch != null && ct.PaymentBatch.IsActive && ct.PaymentBatch.SupplierId == supplierId)))
            .Select(ct => new { ct.TransactionId, ct.TransactionDate, ct.TransactionType, ct.OriginalAmount, ct.ReferenceNumber, ct.PaymentBatchId, ct.Notes })
            .ToListAsync(cancellationToken);

        foreach (var ct in periodCashOut)
        {
            string refNo = !string.IsNullOrWhiteSpace(ct.ReferenceNumber) ? ct.ReferenceNumber
                : ct.PaymentBatchId.HasValue ? $"PAY-{ct.PaymentBatchId.Value}" : $"TX-{ct.TransactionId}";
            rawLines.Add((ct.TransactionDate, 3, ct.TransactionId, ct.TransactionType, refNo,
                string.IsNullOrWhiteSpace(ct.Notes) ? "سند سداد للمورد" : ct.Notes, 0m, MoneyCalculator.RoundDecimal(ct.OriginalAmount)));
        }

        var periodCashIn = await _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && ct.IsIncome && ct.CashFlowDirection == CashFlowDirections.In
                      && ct.CurrencyId == targetCurrencyId && ct.TransactionDate >= start && ct.TransactionDate < endExclusive
                      && (ct.SupplierId == supplierId
                          || (ct.SupplierId == null && ct.PurchaseInvoice != null && ct.PurchaseInvoice.IsActive && ct.PurchaseInvoice.SupplierId == supplierId)
                          || (ct.SupplierId == null && (ct.PurchaseInvoice == null || !ct.PurchaseInvoice.IsActive)
                              && ct.PurchaseReturn != null && ct.PurchaseReturn.IsActive && ct.PurchaseReturn.SupplierId == supplierId)
                          || (ct.SupplierId == null && (ct.PurchaseInvoice == null || !ct.PurchaseInvoice.IsActive)
                              && (ct.PurchaseReturn == null || !ct.PurchaseReturn.IsActive)
                              && ct.PaymentBatch != null && ct.PaymentBatch.IsActive && ct.PaymentBatch.SupplierId == supplierId)))
            .Select(ct => new { ct.TransactionId, ct.TransactionDate, ct.TransactionType, ct.OriginalAmount, ct.ReferenceNumber, ct.Notes })
            .ToListAsync(cancellationToken);

        foreach (var ct in periodCashIn)
        {
            string refNo = !string.IsNullOrWhiteSpace(ct.ReferenceNumber) ? ct.ReferenceNumber : $"TX-{ct.TransactionId}";
            rawLines.Add((ct.TransactionDate, 4, ct.TransactionId, ct.TransactionType, refNo,
                string.IsNullOrWhiteSpace(ct.Notes) ? "استرداد مالي من المورد" : ct.Notes, MoneyCalculator.RoundDecimal(ct.OriginalAmount), 0m));
        }

        // ج) الترتيب الزمني وحساب الرصيد التراكمي بعملة المورد
        decimal running = openingBeforePeriod;
        decimal totalCredit = 0m;
        decimal totalDebit = 0m;
        var finalLines = new List<SupplierStatementLineDto>(rawLines.Count);

        foreach (var row in rawLines.OrderBy(x => x.Date).ThenBy(x => x.SortOrder).ThenBy(x => x.DocId))
        {
            totalCredit = MoneyCalculator.RoundDecimal(totalCredit + row.Credit);
            totalDebit = MoneyCalculator.RoundDecimal(totalDebit + row.Debit);
            running = MoneyCalculator.RoundDecimal(running + row.Credit - row.Debit);

            finalLines.Add(new SupplierStatementLineDto(
                row.Date, row.Type, row.DocId, row.RefNo, row.Desc, row.Credit, row.Debit, running));
        }

        return new SupplierStatementReportDto(
            SupplierId: supplier.SupplierId,
            SupplierName: supplier.Name,
            Phone: supplier.Phone,
            CurrencyId: currency.CurrencyId,
            CurrencyCode: currency.CurrencyCode,
            FromDate: start,
            ToDate: toDate.Date,
            OpeningBalanceBeforePeriod: openingBeforePeriod,
            TotalCreditAmount: totalCredit,
            TotalDebitAmount: totalDebit,
            ClosingBalance: running,
            Lines: finalLines
        );
    }

    // =========================================================================
    // 7. كشف حركة حساب مالي (مطابق 100% لـ View_FinancialAccountDetails بالعملة الأصلية وباليمني)
    // =========================================================================
    public async Task<AccountStatementReportDto?> GetAccountStatementAsync(
        int accountId,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken cancellationToken = default)
    {
        var account = await _dbContext.FinancialAccounts
            .AsNoTracking()
            .Where(a => a.AccountId == accountId)
            .Select(a => new
            {
                a.AccountId,
                a.AccountName,
                a.AccountTypeId,
                a.BaseCurrencyId,
                CurrencyCode = a.BaseCurrency.CurrencyCode
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (account == null)
            return null;

        bool isYerAccount = account.BaseCurrencyId == CurrencyConsts.YER;
        DateTime start = fromDate.Date;
        DateTime endExclusive = toDate.Date.AddDays(1);

        decimal openingBeforeYer = MoneyCalculator.RoundDecimal(
            await _dbContext.CashTransactions
                .AsNoTracking()
                .Where(ct => ct.IsActive && ct.AccountId == accountId && ct.TransactionDate < start)
                .SumAsync(ct => (decimal?)(ct.IsIncome ? ct.AmountYer : -ct.AmountYer), cancellationToken) ?? 0m);

        decimal openingBeforeAccCurr = isYerAccount
            ? openingBeforeYer
            : MoneyCalculator.RoundDecimal(
                await _dbContext.CashTransactions
                    .AsNoTracking()
                    .Where(ct => ct.IsActive && ct.AccountId == accountId && ct.TransactionDate < start)
                    .SumAsync(ct => (decimal?)(ct.IsIncome ? ct.OriginalAmount : -ct.OriginalAmount), cancellationToken) ?? 0m);

        var periodTxs = await _dbContext.CashTransactions
            .AsNoTracking()
            .Where(ct => ct.IsActive && ct.AccountId == accountId
                      && ct.TransactionDate >= start && ct.TransactionDate < endExclusive)
            .OrderBy(ct => ct.TransactionDate)
            .ThenBy(ct => ct.TransactionId)
            .Select(ct => new
            {
                ct.TransactionId,
                ct.TransactionDate,
                ct.TransactionType,
                ct.CashFlowDirection,
                PaymentMethodName = ct.PaymentMethod.MethodName,
                CurrencyCode = ct.Currency.CurrencyCode,
                ct.OriginalAmount,
                ct.ExchangeRateUsed,
                ct.AmountYer,
                ct.IsIncome,
                ct.ReferenceNumber,
                ct.PeriodId,
                ct.Notes
            })
            .ToListAsync(cancellationToken);

        decimal runningYer = openingBeforeYer;
        decimal totalInYer = 0m, totalOutYer = 0m;

        decimal runningAcc = openingBeforeAccCurr;
        decimal totalInAcc = 0m, totalOutAcc = 0m;

        var lines = new List<AccountStatementLineDto>(periodTxs.Count);

        foreach (var tx in periodTxs)
        {
            decimal inYer = tx.IsIncome ? MoneyCalculator.RoundDecimal(tx.AmountYer) : 0m;
            decimal outYer = !tx.IsIncome ? MoneyCalculator.RoundDecimal(tx.AmountYer) : 0m;

            decimal nativeAmt = isYerAccount ? MoneyCalculator.RoundDecimal(tx.AmountYer) : MoneyCalculator.RoundDecimal(tx.OriginalAmount);
            decimal inAcc = tx.IsIncome ? nativeAmt : 0m;
            decimal outAcc = !tx.IsIncome ? nativeAmt : 0m;

            totalInYer = MoneyCalculator.RoundDecimal(totalInYer + inYer);
            totalOutYer = MoneyCalculator.RoundDecimal(totalOutYer + outYer);
            runningYer = MoneyCalculator.RoundDecimal(runningYer + inYer - outYer);

            totalInAcc = MoneyCalculator.RoundDecimal(totalInAcc + inAcc);
            totalOutAcc = MoneyCalculator.RoundDecimal(totalOutAcc + outAcc);
            runningAcc = MoneyCalculator.RoundDecimal(runningAcc + inAcc - outAcc);

            lines.Add(new AccountStatementLineDto(
                tx.TransactionId, tx.TransactionDate, tx.TransactionType, tx.CashFlowDirection,
                tx.PaymentMethodName, tx.CurrencyCode, tx.OriginalAmount, tx.ExchangeRateUsed,
                inYer, outYer, runningYer,
                inAcc, outAcc, runningAcc,
                tx.ReferenceNumber, tx.PeriodId, tx.Notes));
        }

        return new AccountStatementReportDto(
            AccountId: account.AccountId,
            AccountName: account.AccountName,
            AccountTypeId: account.AccountTypeId,
            AccountCurrencyCode: account.CurrencyCode,
            FromDate: start,
            ToDate: toDate.Date,
            OpeningBalanceBeforePeriodYER: openingBeforeYer,
            TotalInYER: totalInYer,
            TotalOutYER: totalOutYer,
            NetChangeYER: MoneyCalculator.RoundDecimal(totalInYer - totalOutYer),
            ClosingBalanceYER: runningYer,
            OpeningBalanceInAccountCurrency: openingBeforeAccCurr,
            TotalInAccountCurrency: totalInAcc,
            TotalOutAccountCurrency: totalOutAcc,
            NetChangeAccountCurrency: MoneyCalculator.RoundDecimal(totalInAcc - totalOutAcc),
            ClosingBalanceInAccountCurrency: runningAcc,
            Lines: lines
        );
    }

    // =========================================================================
    // 8. تقرير فروقات وعجز الكاشيرات والورديات المغلقة
    // =========================================================================
    public async Task<CashierVarianceReportDto> GetCashierVarianceAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        int? cashierUserId,
        bool onlyWithVariance,
        CancellationToken cancellationToken = default)
    {
        DateTime start = fromDate.Date;
        DateTime endExclusive = toDate.Date.AddDays(1);

        var query = _dbContext.Periods
            .AsNoTracking()
            .Where(p => p.IsActive && p.IsClosed
                     && p.ClosedAt.HasValue
                     && p.ClosedAt.Value >= start && p.ClosedAt.Value < endExclusive);

        if (locationId.HasValue && locationId.Value > 0)
            query = query.Where(p => p.Register.LocationId == locationId.Value);

        if (cashierUserId.HasValue && cashierUserId.Value > 0)
            query = query.Where(p => p.OpenedByUserId == cashierUserId.Value);

        if (onlyWithVariance)
            query = query.Where(p => (p.DifferenceYer ?? 0m) != 0m);

        var periodsRaw = await query
            .OrderByDescending(p => p.ClosedAt)
            .Select(p => new
            {
                p.PeriodId,
                p.Name,
                p.Register.LocationId,
                LocationName = p.Register.Location.LocationName,
                p.Register.RegisterName,
                p.OpenedByUserId,
                CashierUsername = p.OpenedByUser.Username,
                CashierFullName = p.OpenedByUser.Username,
                ClosedByUsername = p.ClosedByUser != null ? p.ClosedByUser.Username : null,
                p.StartDate,
                ClosedAt = p.ClosedAt!.Value,
                p.OpeningCashYer,
                ExpectedCashYer = p.ExpectedCashYer ?? 0m,
                ActualCashYer = p.ActualCashYer ?? 0m,
                DifferenceYer = p.DifferenceYer ?? 0m,
                p.ClosingNotes
            })
            .ToListAsync(cancellationToken);

        var periodDtos = periodsRaw
            .Select(p => new ClosedPeriodVarianceDetailDto(
                p.PeriodId, p.Name, p.LocationId, p.LocationName, p.RegisterName,
                p.OpenedByUserId, p.CashierUsername, p.ClosedByUsername,
                p.StartDate, p.ClosedAt,
                MoneyCalculator.RoundDecimal(p.OpeningCashYer),
                MoneyCalculator.RoundDecimal(p.ExpectedCashYer),
                MoneyCalculator.RoundDecimal(p.ActualCashYer),
                MoneyCalculator.RoundDecimal(p.DifferenceYer),
                p.ClosingNotes))
            .ToList();

        var cashierSummaries = periodDtos
            .GroupBy(p => new { p.CashierUserId, p.CashierUsername })
            .Select(g =>
            {
                var fullName = periodsRaw.First(x => x.OpenedByUserId == g.Key.CashierUserId).CashierFullName;
                decimal shortage = MoneyCalculator.RoundDecimal(g.Where(x => x.DifferenceYER < 0m).Sum(x => Math.Abs(x.DifferenceYER)));
                decimal overage = MoneyCalculator.RoundDecimal(g.Where(x => x.DifferenceYER > 0m).Sum(x => x.DifferenceYER));
                decimal net = MoneyCalculator.RoundDecimal(overage - shortage);

                return new CashierVarianceSummaryItemDto(
                    CashierUserId: g.Key.CashierUserId,
                    CashierUsername: g.Key.CashierUsername,
                    CashierFullName: fullName,
                    ClosedPeriodsCount: g.Count(),
                    ShortagePeriodsCount: g.Count(x => x.DifferenceYER < 0m),
                    OveragePeriodsCount: g.Count(x => x.DifferenceYER > 0m),
                    ExactMatchPeriodsCount: g.Count(x => x.DifferenceYER == 0m),
                    TotalShortageYER: shortage,
                    TotalOverageYER: overage,
                    NetVarianceYER: net);
            })
            .OrderBy(c => c.NetVarianceYER) // الأكثر عجزاً يظهر أولاً
            .ToList();

        decimal totalShortage = MoneyCalculator.RoundDecimal(periodDtos.Where(x => x.DifferenceYER < 0m).Sum(x => Math.Abs(x.DifferenceYER)));
        decimal totalOverage = MoneyCalculator.RoundDecimal(periodDtos.Where(x => x.DifferenceYER > 0m).Sum(x => x.DifferenceYER));

        return new CashierVarianceReportDto(
            FromDate: start,
            ToDate: toDate.Date,
            LocationId: locationId,
            CashierUserId: cashierUserId,
            TotalClosedPeriodsCount: periodDtos.Count,
            ShortagePeriodsCount: periodDtos.Count(x => x.DifferenceYER < 0m),
            OveragePeriodsCount: periodDtos.Count(x => x.DifferenceYER > 0m),
            ExactMatchPeriodsCount: periodDtos.Count(x => x.DifferenceYER == 0m),
            TotalShortageYER: totalShortage,
            TotalOverageYER: totalOverage,
            NetVarianceYER: MoneyCalculator.RoundDecimal(totalOverage - totalShortage),
            CashierSummaries: cashierSummaries,
            Periods: periodDtos
        );
    }

    // =========================================================================
    // 9. تقرير الرقابة والإلغاءات والمرتجعات (Anti-Fraud Audit Report)
    // =========================================================================
    public async Task<AuditVoidsAndReturnsReportDto> GetAuditVoidsAndReturnsAsync(
        DateTime fromDate,
        DateTime toDate,
        int? locationId,
        int? userId,
        string category,
        CancellationToken cancellationToken = default)
    {
        DateTime start = fromDate.Date;
        DateTime endExclusive = toDate.Date.AddDays(1);
        string cat = string.IsNullOrWhiteSpace(category) ? "All" : category.Trim();
        bool includeAll = cat.Equals("All", StringComparison.OrdinalIgnoreCase);

        var rawEvents = new List<(string Category, int DocId, string RefNo, DateTime Date, decimal AmountYER, bool IsActive, int? ActorId, int CreatedById, int? LocId, string? Notes)>();

        // 1) فواتير المبيعات الملغاة
        if (includeAll || cat.Equals("CancelledOrders", StringComparison.OrdinalIgnoreCase))
        {
            var q = _dbContext.Orders.AsNoTracking()
                .Where(o => !o.IsActive && o.DeactivatedDate.HasValue
                         && o.DeactivatedDate.Value >= start && o.DeactivatedDate.Value < endExclusive);

            if (locationId.HasValue && locationId.Value > 0)
                q = q.Where(o => o.Period.Register.LocationId == locationId.Value);
            if (userId.HasValue && userId.Value > 0)
                q = q.Where(o => o.DeactivatedByUserId == userId.Value);

            var rows = await q.Select(o => new
            {
                o.OrderId,
                o.ReceiptNumber,
                EventDate = o.DeactivatedDate!.Value,
                o.TotalAmountYer,
                o.DeactivatedByUserId,
                o.CreatedBy,
                LocationId = (int?)o.Period.Register.LocationId,
                o.Notes
            }).ToListAsync(cancellationToken);

            foreach (var r in rows)
                rawEvents.Add(("CANCELLED_ORDER", r.OrderId, r.ReceiptNumber, r.EventDate,
                    MoneyCalculator.RoundDecimal(r.TotalAmountYer), false, r.DeactivatedByUserId, r.CreatedBy, r.LocationId, r.Notes));
        }

        // 2) مرتجعات المبيعات (الفعالة والملغاة)
        if (includeAll || cat.Equals("OrderReturns", StringComparison.OrdinalIgnoreCase))
        {
            var q = _dbContext.OrderReturns.AsNoTracking()
                .Where(r => r.ReturnDate >= start && r.ReturnDate < endExclusive);

            if (locationId.HasValue && locationId.Value > 0)
                q = q.Where(r => r.Period.Register.LocationId == locationId.Value);
            if (userId.HasValue && userId.Value > 0)
                q = q.Where(r => r.CreatedBy == userId.Value || r.DeactivatedByUserId == userId.Value);

            var rows = await q.Select(r => new
            {
                r.ReturnId,
                r.ReturnNumber,
                r.ReturnDate,
                r.TotalRefundAmount,
                r.IsActive,
                r.CreatedBy,
                r.DeactivatedByUserId,
                LocationId = (int?)r.Period.Register.LocationId,
                r.Notes
            }).ToListAsync(cancellationToken);

            foreach (var r in rows)
                rawEvents.Add(("ORDER_RETURN", r.ReturnId, r.ReturnNumber, r.ReturnDate,
                    MoneyCalculator.RoundDecimal(r.TotalRefundAmount), r.IsActive,
                    r.IsActive ? r.CreatedBy : (r.DeactivatedByUserId ?? r.CreatedBy),
                    r.CreatedBy, r.LocationId, r.Notes));
        }

        // 3) حركات الصندوق الملغاة (المستقلة: مصروفات/تحويلات/رأس مال)
        if (includeAll || cat.Equals("CancelledCash", StringComparison.OrdinalIgnoreCase))
        {
            var q = _dbContext.CashTransactions.AsNoTracking()
                .Where(ct => !ct.IsActive && ct.DeactivatedDate.HasValue
                          && ct.DeactivatedDate.Value >= start && ct.DeactivatedDate.Value < endExclusive
                          && !ct.OrderId.HasValue && !ct.OrderReturnId.HasValue
                          && !ct.PurchaseInvoiceId.HasValue && !ct.PurchaseReturnId.HasValue
                          && !ct.PaymentBatchId.HasValue);

            if (locationId.HasValue && locationId.Value > 0)
                q = q.Where(ct => ct.Period != null && ct.Period.Register.LocationId == locationId.Value);
            if (userId.HasValue && userId.Value > 0)
                q = q.Where(ct => ct.DeactivatedByUserId == userId.Value);

            var rows = await q.Select(ct => new
            {
                ct.TransactionId,
                ct.TransactionType,
                EventDate = ct.DeactivatedDate!.Value,
                ct.AmountYer,
                ct.DeactivatedByUserId,
                ct.CreatedBy,
                LocationId = ct.Period != null ? (int?)ct.Period.Register.LocationId : null,
                ct.Notes
            }).ToListAsync(cancellationToken);

            foreach (var r in rows)
                rawEvents.Add(("CANCELLED_CASH", r.TransactionId, $"{r.TransactionType}-{r.TransactionId}", r.EventDate,
                    MoneyCalculator.RoundDecimal(r.AmountYer), false, r.DeactivatedByUserId, r.CreatedBy, r.LocationId, r.Notes));
        }

        // 4) حزم السداد الملغاة (سندات قبض/سداد)
        if (includeAll || cat.Equals("CancelledBatches", StringComparison.OrdinalIgnoreCase))
        {
            var q = _dbContext.PaymentBatches.AsNoTracking()
                .Where(b => !b.IsActive && b.DeactivatedDate.HasValue
                         && b.DeactivatedDate.Value >= start && b.DeactivatedDate.Value < endExclusive);

            if (userId.HasValue && userId.Value > 0)
                q = q.Where(b => b.DeactivatedByUserID == userId.Value);

            var rows = await q.Select(b => new
            {
                b.PaymentBatchID,
                b.BatchType,
                EventDate = b.DeactivatedDate!.Value,
                b.DeactivatedByUserID,
                b.CreatedBy,
                b.Notes
            }).ToListAsync(cancellationToken);

            foreach (var r in rows)
                rawEvents.Add(("CANCELLED_BATCH", r.PaymentBatchID, $"BATCH-{r.PaymentBatchID}", r.EventDate,
                    0m, false, r.DeactivatedByUserID, r.CreatedBy, null, r.Notes));
        }

        // 5) فواتير المشتريات الملغاة
        if (includeAll || cat.Equals("CancelledPurchases", StringComparison.OrdinalIgnoreCase))
        {
            var q = _dbContext.PurchaseInvoices.AsNoTracking()
                .Where(pi => !pi.IsActive && pi.DeactivatedDate.HasValue
                          && pi.DeactivatedDate.Value >= start && pi.DeactivatedDate.Value < endExclusive);

            if (locationId.HasValue && locationId.Value > 0)
                q = q.Where(pi => pi.LocationId == locationId.Value);
            if (userId.HasValue && userId.Value > 0)
                q = q.Where(pi => pi.DeactivatedByUserId == userId.Value);

            var rows = await q.Select(pi => new
            {
                pi.InvoiceId,
                pi.InvoiceNumber,
                EventDate = pi.DeactivatedDate!.Value,
                AmountYER = pi.TotalAmount * pi.ExchangeRate,
                pi.DeactivatedByUserId,
                pi.CreatedBy,
                LocationId = (int?)pi.LocationId,
                pi.Notes
            }).ToListAsync(cancellationToken);

            foreach (var r in rows)
                rawEvents.Add(("CANCELLED_PURCHASE", r.InvoiceId, r.InvoiceNumber, r.EventDate,
                    MoneyCalculator.RoundDecimal(r.AmountYER), false, r.DeactivatedByUserId, r.CreatedBy, r.LocationId, r.Notes));
        }

        // جلب أسماء المستخدمين دفعة واحدة (بدون N+1 أو اعتماد على Navigation Properties)
        var userIds = rawEvents
            .SelectMany(e => e.ActorId.HasValue ? new[] { e.ActorId.Value, e.CreatedById } : new[] { e.CreatedById })
            .Distinct()
            .ToList();

        var usersMap = userIds.Count > 0
            ? await _dbContext.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.Username, cancellationToken)
            : new Dictionary<int, string>();

        var eventDtos = rawEvents
            .OrderByDescending(e => e.Date)
            .ThenByDescending(e => e.DocId)
            .Select(e => new AuditEventItemDto(
                e.Category, e.DocId, e.RefNo, e.Date, e.AmountYER, e.IsActive,
                e.ActorId,
                e.ActorId.HasValue && usersMap.TryGetValue(e.ActorId.Value, out var actorName) ? actorName : null,
                usersMap.TryGetValue(e.CreatedById, out var creatorName) ? creatorName : null,
                e.LocId, e.Notes))
            .ToList();

        var topUsers = eventDtos
            .Where(e => e.ActorUserId.HasValue)
            .GroupBy(e => new { UserId = e.ActorUserId!.Value, Username = e.ActorUsername ?? $"User-{e.ActorUserId.Value}" })
            .Select(g => new UserAuditActivitySummaryDto(
                g.Key.UserId,
                g.Key.Username,
                g.Count(),
                MoneyCalculator.RoundDecimal(g.Sum(x => x.AmountYER))))
            .OrderByDescending(u => u.EventsCount)
            .ThenByDescending(u => u.TotalAmountYER)
            .ToList();

        return new AuditVoidsAndReturnsReportDto(
            FromDate: start,
            ToDate: toDate.Date,
            LocationId: locationId,
            UserId: userId,
            CategoryFilter: cat,
            CancelledOrdersCount: eventDtos.Count(e => e.Category == "CANCELLED_ORDER"),
            CancelledOrdersAmountYER: MoneyCalculator.RoundDecimal(eventDtos.Where(e => e.Category == "CANCELLED_ORDER").Sum(e => e.AmountYER)),
            OrderReturnsCount: eventDtos.Count(e => e.Category == "ORDER_RETURN"),
            OrderReturnsAmountYER: MoneyCalculator.RoundDecimal(eventDtos.Where(e => e.Category == "ORDER_RETURN").Sum(e => e.AmountYER)),
            CancelledCashTransactionsCount: eventDtos.Count(e => e.Category == "CANCELLED_CASH"),
            CancelledCashTransactionsAmountYER: MoneyCalculator.RoundDecimal(eventDtos.Where(e => e.Category == "CANCELLED_CASH").Sum(e => e.AmountYER)),
            CancelledPaymentBatchesCount: eventDtos.Count(e => e.Category == "CANCELLED_BATCH"),
            CancelledPurchaseInvoicesCount: eventDtos.Count(e => e.Category == "CANCELLED_PURCHASE"),
            CancelledPurchaseInvoicesAmountYER: MoneyCalculator.RoundDecimal(eventDtos.Where(e => e.Category == "CANCELLED_PURCHASE").Sum(e => e.AmountYER)),
            TopUsersByActivity: topUsers,
            Events: eventDtos
        );
    }

    // =========================================================================
    // 10. تقرير الأصناف قريبة انتهاء الصلاحية والمنتهية (Expiry Alerts)
    // =========================================================================
    public async Task<ExpiryAlertsReportDto> GetExpiryAlertsAsync(
        int daysAhead,
        int? locationId,
        bool onlyInStock,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        DateOnly today = DateOnly.FromDateTime(_dateTime.Today);
        DateOnly threshold = today.AddDays(daysAhead);

        var query = _dbContext.PurchaseInvoiceDetails
            .AsNoTracking()
            .Where(d => d.IsActive && d.Invoice.IsActive
                     && d.ExpiryDate.HasValue && d.ExpiryDate.Value <= threshold
                     && d.Unit.Product.IsActive && d.Invoice.Location.IsActive);

        if (locationId.HasValue && locationId.Value > 0)
            query = query.Where(d => d.Invoice.LocationId == locationId.Value);

        var rawDetails = await query
            .OrderBy(d => d.ExpiryDate)
            .ThenBy(d => d.DetailId)
            .Select(d => new
            {
                d.DetailId,
                d.InvoiceId,
                d.Invoice.InvoiceNumber,
                d.Invoice.SupplierId,
                SupplierName = d.Invoice.Supplier.Name,
                d.Invoice.LocationId,
                LocationName = d.Invoice.Location.LocationName,
                d.Unit.ProductId,
                ProductName = d.Unit.Product.Name,
                d.Unit.UnitName,
                ExpiryDate = d.ExpiryDate!.Value,
                PurchasedBaseQty = (d.Quantity + d.BonusQuantity) * d.PiecesPerUnitSnapshot,
                BaseUnitCostYER = d.PiecesPerUnitSnapshot > 0m
                    ? d.EffectiveUnitCostYer / d.PiecesPerUnitSnapshot
                    : d.EffectiveUnitCostYer
            })
            .ToListAsync(cancellationToken);

        if (rawDetails.Count == 0)
        {
            return new ExpiryAlertsReportDto(
                today, daysAhead, locationId, onlyInStock, 0, 0, 0, 0m,
                new PagedResult<ExpiryAlertItemDto>
                {
                    Items = Array.Empty<ExpiryAlertItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                });
        }

        // جلب أرصدة المخزون الفعلية الحالية دفعة واحدة للمنتجات والمواقع المعنية
        var productIds = rawDetails.Select(x => x.ProductId).Distinct().ToList();
        var locIds = rawDetails.Select(x => x.LocationId).Distinct().ToList();

        var stockMap = (await _dbContext.InventoryBalances
            .AsNoTracking()
            .Where(b => productIds.Contains(b.ProductId) && locIds.Contains(b.LocationId))
            .Select(b => new { b.LocationId, b.ProductId, b.Quantity })
            .ToListAsync(cancellationToken))
            .ToDictionary(b => (b.LocationId, b.ProductId), b => b.Quantity);

        var builtItems = new List<ExpiryAlertItemDto>(rawDetails.Count);
        foreach (var d in rawDetails)
        {
            stockMap.TryGetValue((d.LocationId, d.ProductId), out decimal currentStock);
            if (onlyInStock && currentStock <= 0m) continue;

            int daysRemaining = d.ExpiryDate.DayNumber - today.DayNumber;
            string status = daysRemaining <= 0 ? "EXPIRED" : (daysRemaining <= 15 ? "CRITICAL" : "WARNING");

            decimal baseCost = Math.Round(d.BaseUnitCostYER, 4);
            decimal atRiskQty = Math.Min(currentStock, Math.Round(d.PurchasedBaseQty, 3));
            decimal atRiskVal = MoneyCalculator.RoundDecimal(Math.Max(0m, atRiskQty) * baseCost);

            builtItems.Add(new ExpiryAlertItemDto(
                d.DetailId, d.InvoiceId, d.InvoiceNumber,
                d.SupplierId, d.SupplierName, d.LocationId, d.LocationName,
                d.ProductId, d.ProductName, d.UnitName,
                d.ExpiryDate, daysRemaining, status,
                Math.Round(d.PurchasedBaseQty, 3), Math.Round(currentStock, 3),
                baseCost, atRiskVal));
        }

        int totalCount = builtItems.Count;
        int expiredCount = builtItems.Count(x => x.AlertStatus == "EXPIRED");
        int criticalCount = builtItems.Count(x => x.AlertStatus == "CRITICAL");
        int warningCount = builtItems.Count(x => x.AlertStatus == "WARNING");
        decimal totalAtRisk = MoneyCalculator.RoundDecimal(builtItems.Sum(x => x.AtRiskCostValueYER));

        int maxPage = totalCount == 0 ? 1 : (int)Math.Ceiling((double)totalCount / pageSize);
        if (pageNumber > maxPage) pageNumber = maxPage;

        var paged = builtItems.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();

        return new ExpiryAlertsReportDto(
            today, daysAhead, locationId, onlyInStock,
            expiredCount, criticalCount, warningCount, totalAtRisk,
            new PagedResult<ExpiryAlertItemDto>
            {
                Items = paged,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            });
    }

    // =========================================================================
    // 11. تقرير النواقص وإعادة الطلب (Low Stock / Reorder Alerts)
    // =========================================================================
    public async Task<LowStockAlertsReportDto> GetLowStockAlertsAsync(
        int? locationId,
        int? categoryId,
        bool onlyOutOfStock,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        HashSet<int>? catIds = null;
        if (categoryId.HasValue && categoryId.Value > 0)
            catIds = await GetCategoryAndDescendantIdsAsync(categoryId.Value, cancellationToken);

        List<(int ProductId, string ProductName, int CategoryId, string CategoryName, string? BaseUnitName, string? Barcode, decimal CurrentQty, decimal MinLevel, decimal BaseCost)> rawLowStock;

        if (!locationId.HasValue || locationId.Value <= 0)
        {
            // استثمار ViewInventoryValuations مباشرة لإجمالي كل المواقع النشطة
            var q = _dbContext.ViewInventoryValuations.AsNoTracking()
                .Where(v => onlyOutOfStock ? v.TotalBaseQuantity <= 0m : v.TotalBaseQuantity <= v.MinStockLevel);

            if (catIds != null)
                q = q.Where(v => catIds.Contains(v.CategoryId));

            var rows = await q
                .Select(v => new
                {
                    v.ProductId,
                    v.ProductName,
                    v.CategoryId,
                    v.CategoryName,
                    v.UnitName,
                    v.Barcode,
                    v.TotalBaseQuantity,
                    v.MinStockLevel,
                    v.BaseUnitCostYER
                })
                .ToListAsync(cancellationToken);

            rawLowStock = rows.Select(v => (
                v.ProductId, v.ProductName, v.CategoryId, v.CategoryName,
                (string?)v.UnitName, (string?)v.Barcode,
                v.TotalBaseQuantity, v.MinStockLevel, v.BaseUnitCostYER)).ToList();
        }
        else
        {
            int locId = locationId.Value;
            var productsQuery = _dbContext.Products.AsNoTracking().Where(p => p.IsActive);
            if (catIds != null)
                productsQuery = productsQuery.Where(p => catIds.Contains(p.CategoryId));

            var locRows = await productsQuery
                .Select(p => new
                {
                    p.ProductId,
                    p.Name,
                    p.CategoryId,
                    CategoryName = p.Category!.Name,
                    p.MinStockLevel,
                    LocQty = p.InventoryBalances
                        .Where(b => b.LocationId == locId)
                        .Select(b => (decimal?)b.Quantity)
                        .FirstOrDefault() ?? 0m,
                    BaseUnit = p.ProductUnits
                        .Where(u => u.IsActive && u.PiecesPerUnit == 1m)
                        .Select(u => new
                        {
                            u.UnitName,
                            u.Barcode,
                            CurrentCost = u.ProductPriceHistories
                                .Where(ph => ph.IsCurrent && ph.IsActive == true)
                                .Select(ph => (decimal?)ph.EffectiveCost)
                                .FirstOrDefault() ?? 0m
                        })
                        .FirstOrDefault()
                })
                .Where(x => onlyOutOfStock ? x.LocQty <= 0m : x.LocQty <= x.MinStockLevel)
                .ToListAsync(cancellationToken);

            rawLowStock = locRows.Select(x => (
                x.ProductId, x.Name, x.CategoryId, x.CategoryName,
                x.BaseUnit?.UnitName, x.BaseUnit?.Barcode,
                x.LocQty, x.MinStockLevel, x.BaseUnit?.CurrentCost ?? 0m)).ToList();
        }

        int totalCount = rawLowStock.Count;
        int outOfStockCount = rawLowStock.Count(x => x.CurrentQty <= 0m);

        if (totalCount == 0)
        {
            return new LowStockAlertsReportDto(
                locationId, categoryId, onlyOutOfStock, 0, 0,
                new PagedResult<LowStockAlertItemDto>
                {
                    Items = Array.Empty<LowStockAlertItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                });
        }

        var sorted = rawLowStock
            .OrderBy(x => x.CurrentQty <= 0m ? 0 : 1)
            .ThenByDescending(x => x.MinLevel - x.CurrentQty)
            .ThenBy(x => x.ProductName)
            .ToList();

        int maxPage = (int)Math.Ceiling((double)totalCount / pageSize);
        if (pageNumber > maxPage) pageNumber = maxPage;

        var pageSlice = sorted.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        var sliceProductIds = pageSlice.Select(x => x.ProductId).ToList();

        // جلب آخر مورد وآخر تكلفة شراء لمنتجات الصفحة الحالية دفعة واحدة (بدون N+1!)
        var lastPurchases = await _dbContext.PurchaseInvoiceDetails
            .AsNoTracking()
            .Where(d => d.IsActive && d.Invoice.IsActive && sliceProductIds.Contains(d.Unit.ProductId))
            .Select(d => new
            {
                d.Unit.ProductId,
                d.Invoice.SupplierId,
                SupplierName = d.Invoice.Supplier.Name,
                d.Invoice.InvoiceDate,
                d.DetailId,
                BaseCost = d.PiecesPerUnitSnapshot > 0m ? d.EffectiveUnitCostYer / d.PiecesPerUnitSnapshot : d.EffectiveUnitCostYer
            })
            .ToListAsync(cancellationToken);

        var lastPurchaseMap = lastPurchases
            .GroupBy(x => x.ProductId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(x => x.InvoiceDate).ThenByDescending(x => x.DetailId).First());

        var pagedDtos = pageSlice.Select(x =>
        {
            lastPurchaseMap.TryGetValue(x.ProductId, out var lp);
            decimal shortage = Math.Max(0m, Math.Round(x.MinLevel - x.CurrentQty, 3));

            return new LowStockAlertItemDto(
                x.ProductId, x.ProductName, x.CategoryId, x.CategoryName,
                x.BaseUnitName, x.Barcode,
                Math.Round(x.CurrentQty, 3), Math.Round(x.MinLevel, 3), shortage,
                x.CurrentQty <= 0m,
                Math.Round(x.BaseCost, 4),
                lp?.SupplierId, lp?.SupplierName, lp?.InvoiceDate,
                lp != null ? Math.Round(lp.BaseCost, 4) : null);
        }).ToList();

        return new LowStockAlertsReportDto(
            locationId, categoryId, onlyOutOfStock,
            totalCount, outOfStockCount,
            new PagedResult<LowStockAlertItemDto>
            {
                Items = pagedDtos,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            });
    }


    #endregion
}