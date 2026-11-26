using Application.Common.Models;
using Application.DTOs.Customers;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Entities_Views;
using MediatR;


namespace Application.Features.Customers.Queries.GetCustomerUnpaidOrders
{
    public class GetCustomerUnpaidOrdersQueryHandler : IRequestHandler<GetCustomerUnpaidOrdersQuery, Result<CustomerUnpaidSummaryDto>>
    {
        // 🌟 تم تحديث اسم الكيان (Entity) ليتطابق مع اسم الـ View الجديد في الداتا بيز
        private readonly IGenericRepository<View_CustomerOutstandingInvoices> _outstandingInvoiceViewRepo;
        private readonly ICustomerRepository _customerRepo;
        private readonly ICurrentUserService _currentUser; // 👈 حقن خدمة التوكن


        public GetCustomerUnpaidOrdersQueryHandler(
            IGenericRepository<View_CustomerOutstandingInvoices> outstandingInvoiceViewRepo,
            ICustomerRepository customerRepo,
            ICurrentUserService currentUser)
        {
            _outstandingInvoiceViewRepo = outstandingInvoiceViewRepo;
            _customerRepo = customerRepo;
            _currentUser = currentUser;
        }

        public async Task<Result<CustomerUnpaidSummaryDto>> Handle(GetCustomerUnpaidOrdersQuery request, CancellationToken cancellationToken)
        {
            if (request.CustomerId <= 0)
                return Result<CustomerUnpaidSummaryDto>.Failure("رقم العميل غير صالح.", 400);

            // 1. جلب بيانات العميل وصافي رصيده النهائي + الرصيد الافتتاحي المتبقي من View_CustomerFullDetails
            var customerData = await _customerRepo.GetCustomerDetailsWithBalanceAsync(request.CustomerId);

            if (customerData is null)
            {
                return Result<CustomerUnpaidSummaryDto>.Failure("لم يتم العثور على العميل المطلوب.",404);
            }

           if (!customerData.IsActive)
                return Result<CustomerUnpaidSummaryDto>.Failure("العميل غير نشط حالياً.", 400);

            // 2. جلب الفواتير غير المسددة من View_CustomerOutstandingInvoices مرتبة بـ FIFO (الأقدم أولاً)
            var unpaidInvoices = await _outstandingInvoiceViewRepo.GetAllAsync(
                predicate: v => v.CustomerID == request.CustomerId,
                selector: v => new UnpaidOrderItemDto(
                    v.OrderID,
                    v.ReceiptNumber,
                    v.OrderDate,
                    v.LocationID,
                    v.LocationName,
                    v.PaymentStatusID,
                    v.PaymentStatusName,
                    v.OriginalTotalAmountYER,
                    v.GrossReturnedAmountYER,
                    v.NetOrderAmountYER,
                    v.PreviouslyPaidAmountYER,
                    v.CashRefundedAmountYER,
                    v.NetPaidAmountYER,
                    v.RemainingDebtYER
                ),
                orderBy: q => q.OrderBy(v => v.OrderDate).ThenBy(v => v.OrderID)

            );

            // 3. تجميع المبالغ وتغليف النتيجة بدقة 100%
            decimal totalInvoicesDebtYER = MoneyCalculator.RoundDecimal(unpaidInvoices.Sum(i => i.RemainingDebtYER));
            decimal remainingOpeningBalanceYER = Math.Max(0m, MoneyCalculator.RoundDecimal(customerData.RemainingOpeningBalance));

            var summaryDto = new CustomerUnpaidSummaryDto(
                CustomerId: customerData.CustomerId,
                CustomerName: customerData.Name,
                OriginalOpeningBalanceYER: customerData.OpeningBalance,
                RemainingOpeningBalanceYER: remainingOpeningBalanceYER,
                TotalUnpaidInvoicesDebtYER: totalInvoicesDebtYER,
                TotalNetDebtYER: customerData.NetBalance,
                UnpaidInvoices: unpaidInvoices
            );

            return Result<CustomerUnpaidSummaryDto>.Success(summaryDto, 200, "تم جلب الفواتير المستحقة بنجاح.");
        }
    }
}