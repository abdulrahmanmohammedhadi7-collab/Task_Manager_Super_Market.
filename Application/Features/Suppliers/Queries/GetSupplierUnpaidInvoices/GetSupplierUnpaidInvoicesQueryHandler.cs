using Application.Common.Models;
using Application.DTOs.Suppliers;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Domain.Entities_Views;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierUnpaidInvoices
{

    public class GetSupplierUnpaidInvoicesQueryHandler: IRequestHandler<GetSupplierUnpaidInvoicesQuery, Result<SupplierUnpaidSummaryDto>>
    {
        private readonly IGenericRepository<ViewSupplierFullDetails> _supplierViewRepo;
        private readonly IGenericRepository<ViewSupplierOutstandingInvoice> _outstandingViewRepo;

        public GetSupplierUnpaidInvoicesQueryHandler(
            IGenericRepository<ViewSupplierFullDetails> supplierViewRepo,
            IGenericRepository<ViewSupplierOutstandingInvoice> outstandingViewRepo)
        {
            _supplierViewRepo = supplierViewRepo;
            _outstandingViewRepo = outstandingViewRepo;
        }

        public async Task<Result<SupplierUnpaidSummaryDto>> Handle(GetSupplierUnpaidInvoicesQuery request, CancellationToken cancellationToken)
        {
            if (request.SupplierId <= 0)
                return Result<SupplierUnpaidSummaryDto>.Failure("رقم المورد غير صالح.", 400);


            // 1. جلب بيانات المورد وأرصدته لكل عملة من View_SupplierFullDetails
            var supplierRows = await _supplierViewRepo.GetAllAsync(
                predicate: v => v.SupplierID == request.SupplierId
                             && (!request.CurrencyId.HasValue || request.CurrencyId.Value <= 0 || v.CurrencyID == request.CurrencyId.Value),
                selector: v => new
                {
                    v.SupplierID,
                    v.Name,
                    v.IsActive,
                    v.CurrencyID,
                    v.CurrencyCode,
                    v.OpeningBalance,
                    v.RemainingOpeningBalance,
                    v.NetBalance
                });

            if (supplierRows.Count == 0 || !supplierRows[0].IsActive)
                return Result<SupplierUnpaidSummaryDto>.Failure("المورد المطلوب غير موجود أو موقوف.", 404);

            // 2. جلب الفواتير غير المسددة مرتبة بـ FIFO من View_SupplierOutstandingInvoices
            var unpaidInvoices = await _outstandingViewRepo.GetAllAsync(
                predicate: v => v.SupplierID == request.SupplierId
                             && (!request.CurrencyId.HasValue || request.CurrencyId.Value <= 0 || v.CurrencyID == request.CurrencyId.Value),
                selector: v => new SupplierUnpaidInvoiceItemDto(
                    v.InvoiceID, v.InvoiceNumber, v.SupplierInvoiceNo, v.InvoiceDate,
                    v.LocationID, v.LocationName, v.CurrencyID, v.CurrencyCode, v.ExchangeRate,
                    v.PaymentStatusID, v.PaymentStatusName,
                    v.OriginalTotalAmount, v.GrossReturnedAmount, v.NetInvoiceAmount,
                    v.PreviouslyPaidAmount, v.CashRefundedAmount, v.NetPaidAmount, v.RemainingDebtAmount
                ),
                orderBy: q => q.OrderBy(v => v.InvoiceDate).ThenBy(v => v.InvoiceID));

            var invoicesByCurrency = unpaidInvoices.ToLookup(i => i.CurrencyId);

            // 3. تجميع ملخص كل عملة مع فواتيرها المعلقة ورصيدها الافتتاحي المتبقي
            var currencySummaries = supplierRows.Select(row =>
            {
                var currInvoices = invoicesByCurrency[row.CurrencyID].ToList();
                decimal totalInvoicesDebt = MoneyCalculator.RoundDecimal(currInvoices.Sum(i => i.RemainingDebtAmount));

                return new SupplierCurrencyDebtSummaryDto(
                    CurrencyId: row.CurrencyID,
                    CurrencyCode: row.CurrencyCode,
                    OriginalOpeningBalance: row.OpeningBalance,
                    RemainingOpeningBalance: Math.Max(0m, MoneyCalculator.RoundDecimal(row.RemainingOpeningBalance)),
                    TotalUnpaidInvoicesDebt: totalInvoicesDebt,
                    TotalNetDebt: row.NetBalance,
                    UnpaidInvoices: currInvoices
                );
            }).ToList();

            var summaryDto = new SupplierUnpaidSummaryDto(
                SupplierId: supplierRows[0].SupplierID,
                SupplierName: supplierRows[0].Name,
                Currencies: currencySummaries
            );

            return Result<SupplierUnpaidSummaryDto>.Success(summaryDto, 200, "تم جلب مستحقات وفواتير المورد بنجاح.");
        }
    }
}
