using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.PurchaseInvoices.Queries.GetPurchaseInvoiceDetails
{
    public class GetPurchaseInvoiceDetailsQueryHandler: IRequestHandler<GetPurchaseInvoiceDetailsQuery, Result<PurchaseInvoiceFullDetailsDto>>
    {
        private readonly IPurchaseInvoiceRepository _repo;
        public GetPurchaseInvoiceDetailsQueryHandler(IPurchaseInvoiceRepository repo) => _repo = repo;

        public async Task<Result<PurchaseInvoiceFullDetailsDto>> Handle(
            GetPurchaseInvoiceDetailsQuery request, CancellationToken cancellationToken)
        {
            bool hasId = request.InvoiceId.HasValue && request.InvoiceId.Value > 0;
            bool hasNo = !string.IsNullOrWhiteSpace(request.InvoiceNumber);

            if (hasId == hasNo)
                return Result<PurchaseInvoiceFullDetailsDto>.Failure("يرجى تحديد إما رقم المعرف (InvoiceId) أو رقم الفاتورة (InvoiceNumber) فقط.", 400);

            var details = await _repo.GetPurchaseInvoiceFullDetailsAsync(request.InvoiceId, request.InvoiceNumber, cancellationToken);
            if (details == null)
                return Result<PurchaseInvoiceFullDetailsDto>.Failure("فاتورة المشتريات المطلوبة غير موجودة.", 404);

            return Result<PurchaseInvoiceFullDetailsDto>.Success(details, 200, "تم جلب تفاصيل فاتورة المشتريات بنجاح.");
        }
    }
}
