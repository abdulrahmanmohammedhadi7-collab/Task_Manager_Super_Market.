

using Application.DTOs.Periods;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace Inferastructure.Repositories
{
    public class PeriodRepository : GenericRepository<Period>, IPeriodRepository
    {
        public PeriodRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<string?> GetLinkedRecordsConflictReasonAsync(int periodId, CancellationToken cancellationToken = default)
        {
            var links = await _dbContext.Periods
                .AsNoTracking()
                .Where(p => p.PeriodId == periodId)
                .Select(p => new
                {
                    HasOrders = p.Orders.Any(),
                    HasOrderReturns = p.OrderReturns.Any(),
                    HasCashTransactions = p.CashTransactions.Any(),
                    HasPaymentBatches = p.PaymentBatches.Any(),
                    HasPurchaseInvoices = p.PurchaseInvoices.Any(),
                    HasPurchaseReturns = p.PurchaseReturns.Any(),
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (links == null) return null;

            if (links.HasOrders) return "فواتير مبيعات";
            if (links.HasOrderReturns) return "مرتجعات مبيعات";
            if (links.HasCashTransactions) return "حركات صندوق";
            if (links.HasPaymentBatches) return "حزم سداد";
            if (links.HasPurchaseInvoices) return "فواتير مشتريات";
            if (links.HasPurchaseReturns) return "مرتجعات مشتريات";

            return null;
        }
        public async Task<PagedResult<PeriodListItemDto>> GetPeriodsPagedAsync(string? searchTerm,int? registerId,int? locationId,int? openedByUserId,bool? isClosed,bool? hasDifference,DateTime? fromDate,DateTime? toDate,bool? isActive,int pageNumber,int pageSize,CancellationToken cancellationToken = default)
        {
            // 1. حماية أرقام الصفحات مبكراً
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            // 2. تجهيز الاستعلام الأساسي
            var query = _dbContext.Periods
                .AsNoTracking()
                .AsQueryable();

            // 3. تطبيق الفلاتر ديناميكياً
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(p =>
                    p.Name.Contains(term) ||
                    p.Register.RegisterName.Contains(term) ||
                    p.OpenedByUser.Username.Contains(term));
            }

            if (registerId.HasValue && registerId.Value > 0)
                query = query.Where(p => p.RegisterId == registerId.Value);

            if (locationId.HasValue && locationId.Value > 0)
                query = query.Where(p => p.Register.LocationId == locationId.Value);

            if (openedByUserId.HasValue && openedByUserId.Value > 0)
                query = query.Where(p => p.OpenedByUserId == openedByUserId.Value);

            if (isClosed.HasValue)
                query = query.Where(p => p.IsClosed == isClosed.Value);

            // فلتر ذكي للمحاسب: الورديات المغلقة التي فيها عجز أو زيادة فقط، أو المتوازنة فقط
            if (hasDifference.HasValue)
            {
                if (hasDifference.Value)
                    query = query.Where(p => p.IsClosed && p.DifferenceYer != 0m);
                else
                    query = query.Where(p => p.IsClosed && p.DifferenceYer == 0m);
            }

            if (fromDate.HasValue)
            {
                DateTime startOfDay = fromDate.Value.Date;
                query = query.Where(p => p.StartDate >= startOfDay);
            }

            if (toDate.HasValue)
            {
                DateTime startOfNextDay = toDate.Value.Date.AddDays(1);
                query = query.Where(p => p.StartDate < startOfNextDay);
            }

            if (isActive.HasValue)
                query = query.Where(p => p.IsActive == isActive.Value);

            // 4. العدد الكلي والخروج المبكر
            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<PeriodListItemDto>
                {
                    Items = Array.Empty<PeriodListItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            int maxPageNumber = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPageNumber) pageNumber = maxPageNumber;

            // 5. الترتيب (الأحدث أولاً يضرب IX_Periods_StartDate) والتقطيع والـ Projection
            var items = await query
                .OrderByDescending(p => p.StartDate)
                .ThenByDescending(p => p.PeriodId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new PeriodListItemDto(
                    p.PeriodId,
                    p.Name,
                    p.RegisterId,
                    p.Register.RegisterName,
                    p.Register.LocationId,
                    p.Register.Location.LocationName,
                    p.OpenedByUserId,
                    p.OpenedByUser.Username, // ⚠️ تأكد من اسم خاصية التنقل في Period.cs
                    p.ClosedByUserId,
                    p.ClosedByUser != null ? p.ClosedByUser.Username : null, // ⚠️ تأكد من اسم خاصية التنقل في Period.cs
                    p.StartDate,
                    p.ClosedAt,
                    p.OpeningCashYer,
                    p.ExpectedCashYer,
                    p.ActualCashYer,
                    p.DifferenceYer ?? 0m,
                    p.IsClosed,
                    p.IsActive
                ))
                .ToListAsync(cancellationToken);

            return new PagedResult<PeriodListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }
        public async Task<PeriodSummaryDto?> GetPeriodSummaryByIdAsync(int periodId, CancellationToken cancellationToken = default)
        {
            const int MainDrawerAccountId = 1;

            // 1. بيانات رأس الوردية
            var header = await _dbContext.Periods
                .AsNoTracking()
                .Where(p => p.PeriodId == periodId)
                .Select(p => new
                {
                    p.PeriodId,
                    p.Name,
                    p.RegisterId,
                    RegisterName = p.Register.RegisterName,
                    LocationId = p.Register.LocationId,
                    LocationName = p.Register.Location.LocationName,
                    p.OpenedByUserId,
                    OpenedByUsername = p.OpenedByUser.Username, // ⚠️ تأكد من اسم خاصية التنقل
                    p.ClosedByUserId,
                    ClosedByUsername = p.ClosedByUser != null ? p.ClosedByUser.Username : null, // ⚠️ تأكد من اسم خاصية التنقل
                    p.StartDate,
                    p.ClosedAt,
                    p.IsClosed,
                    p.IsActive,
                    p.ClosingNotes,
                    p.OpeningCashYer,
                    p.ExpectedCashYer,
                    p.ActualCashYer,
                    DifferenceYer = p.DifferenceYer ?? 0m
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (header == null)
                return null;

            // 2. مجاميع المبيعات
            var orderStats = await _dbContext.Orders
                .AsNoTracking()
                .Where(o => o.PeriodId == periodId && o.IsActive)
                .GroupBy(o => o.PeriodId)
                .Select(g => new
                {
                    Count = g.Count(),
                    TotalSalesYER = g.Sum(o => o.TotalAmountYer),
                    TotalDiscountsYER = g.Sum(o => o.DiscountAmount),
                    TotalTaxesYER = g.Sum(o => o.TaxAmount)
                })
                .FirstOrDefaultAsync(cancellationToken);

            // 3. مجاميع المرتجعات
            var returnStats = await _dbContext.OrderReturns
                .AsNoTracking()
                .Where(r => r.PeriodId == periodId && r.IsActive)
                .GroupBy(r => r.PeriodId)
                .Select(g => new
                {
                    Count = g.Count(),
                    TotalRefundsYER = g.Sum(r => r.TotalRefundAmount)
                })
                .FirstOrDefaultAsync(cancellationToken);

            // 4. تجميع حركات الصندوق والبنوك والعملات داخل SQL
            var cashGrouped = await _dbContext.CashTransactions
                .AsNoTracking()
                .Where(ct => ct.PeriodId == periodId && ct.IsActive)
                .GroupBy(ct => new
                {
                    ct.AccountId,
                    AccountName = ct.Account.AccountName,
                    ct.MethodId,
                    MethodName = ct.PaymentMethod.MethodName,
                    ct.CurrencyId,
                    CurrencyCode = ct.Currency.CurrencyCode,
                    ct.TransactionType,
                    ct.IsIncome
                })
                .Select(g => new
                {
                    g.Key.AccountId,
                    g.Key.AccountName,
                    g.Key.MethodId,
                    g.Key.MethodName,
                    g.Key.CurrencyId,
                    g.Key.CurrencyCode,
                    g.Key.TransactionType,
                    g.Key.IsIncome,
                    TotalOriginal = g.Sum(ct => ct.OriginalAmount),
                    TotalYER = g.Sum(ct => ct.AmountYer)
                })
                .ToListAsync(cancellationToken);

            // =========================================================
            // 🧮 تجميع وتنسيق الأرقام في الذاكرة
            // =========================================================
            var operationalMovements = cashGrouped
                .Where(x => x.TransactionType != TransactionTypes.Adjustment)
                .ToList();

            decimal drawerCashInYER = MoneyCalculator.RoundDecimal(operationalMovements
                .Where(x => x.AccountId == MainDrawerAccountId && x.IsIncome)
                .Sum(x => x.TotalYER));

            decimal drawerCashOutYER = MoneyCalculator.RoundDecimal(operationalMovements
                .Where(x => x.AccountId == MainDrawerAccountId && !x.IsIncome)
                .Sum(x => x.TotalYER));

            decimal closingAdjustmentYER = MoneyCalculator.RoundDecimal(cashGrouped
                .Where(x => x.AccountId == MainDrawerAccountId && x.TransactionType == TransactionTypes.Adjustment)
                .Sum(x => x.IsIncome ? x.TotalYER : -x.TotalYER));

            decimal expectedCashYER = header.IsClosed
                ? (header.ExpectedCashYer ?? 0m)
                : MoneyCalculator.RoundDecimal(header.OpeningCashYer + drawerCashInYER - drawerCashOutYER);

            var breakdown = operationalMovements
                .GroupBy(x => new
                {
                    x.AccountId,
                    x.AccountName,
                    x.MethodId,
                    x.MethodName,
                    x.CurrencyId,
                    x.CurrencyCode
                })
                .Select(g =>
                {
                    decimal inOrig = MoneyCalculator.RoundDecimal(g.Where(x => x.IsIncome).Sum(x => x.TotalOriginal));
                    decimal outOrig = MoneyCalculator.RoundDecimal(g.Where(x => !x.IsIncome).Sum(x => x.TotalOriginal));
                    decimal inYer = MoneyCalculator.RoundDecimal(g.Where(x => x.IsIncome).Sum(x => x.TotalYER));
                    decimal outYer = MoneyCalculator.RoundDecimal(g.Where(x => !x.IsIncome).Sum(x => x.TotalYER));

                    return new PeriodAccountCurrencyBreakdownDto(
                        AccountId: g.Key.AccountId,
                        AccountName: g.Key.AccountName,
                        MethodId: g.Key.MethodId,
                        MethodName: g.Key.MethodName,
                        CurrencyId: g.Key.CurrencyId,
                        CurrencyCode: g.Key.CurrencyCode,
                        TotalInOriginal: inOrig,
                        TotalOutOriginal: outOrig,
                        TotalInYER: inYer,
                        TotalOutYER: outYer,
                        NetAmountYER: MoneyCalculator.RoundDecimal(inYer - outYer)
                    );
                })
                .OrderBy(b => b.AccountId)
                .ThenBy(b => b.MethodId)
                .ThenBy(b => b.CurrencyId)
                .ToList();

            decimal totalSalesYER = MoneyCalculator.RoundDecimal(orderStats?.TotalSalesYER ?? 0m);
            decimal totalReturnsYER = MoneyCalculator.RoundDecimal(returnStats?.TotalRefundsYER ?? 0m);

            return new PeriodSummaryDto(
                PeriodId: header.PeriodId,
                PeriodName: header.Name,
                RegisterId: header.RegisterId,
                RegisterName: header.RegisterName,
                LocationId: header.LocationId,
                LocationName: header.LocationName,
                OpenedByUserId: header.OpenedByUserId,
                OpenedByUsername: header.OpenedByUsername,
                ClosedByUserId: header.ClosedByUserId,
                ClosedByUsername: header.ClosedByUsername,
                StartDate: header.StartDate,
                ClosedAt: header.ClosedAt,
                IsClosed: header.IsClosed,
                IsActive: header.IsActive,
                ClosingNotes: header.ClosingNotes,
                TotalOrdersCount: orderStats?.Count ?? 0,
                TotalSalesAmountYER: totalSalesYER,
                TotalDiscountsYER: MoneyCalculator.RoundDecimal(orderStats?.TotalDiscountsYER ?? 0m),
                TotalTaxesYER: MoneyCalculator.RoundDecimal(orderStats?.TotalTaxesYER ?? 0m),
                TotalReturnsCount: returnStats?.Count ?? 0,
                TotalReturnsAmountYER: totalReturnsYER,
                NetSalesAfterReturnsYER: MoneyCalculator.RoundDecimal(totalSalesYER - totalReturnsYER),
                OpeningCashYER: header.OpeningCashYer,
                DrawerCashInYER: drawerCashInYER,
                DrawerCashOutYER: drawerCashOutYER,
                ExpectedCashYER: expectedCashYER,
                ActualCashYER: header.ActualCashYer,
                DifferenceYER: header.DifferenceYer,
                ClosingAdjustmentYER: closingAdjustmentYER,
                CashBreakdown: breakdown
            );
        }
    }
}
