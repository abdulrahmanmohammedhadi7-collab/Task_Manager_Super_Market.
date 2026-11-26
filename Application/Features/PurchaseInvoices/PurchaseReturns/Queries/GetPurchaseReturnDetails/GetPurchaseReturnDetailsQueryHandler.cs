using Application.Common.Models;
using Application.DTOs.PurchaseInvoices;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.PurchaseInvoices.PurchaseReturns.Queries.GetPurchaseReturnDetails
{
    public class GetPurchaseReturnDetailsQueryHandler: IRequestHandler<GetPurchaseReturnDetailsQuery, Result<PurchaseReturnFullDetailsDto>>
    {
        private readonly IPurchaseInvoiceRepository _repo;
        public GetPurchaseReturnDetailsQueryHandler(IPurchaseInvoiceRepository repo) => _repo = repo;

        public async Task<Result<PurchaseReturnFullDetailsDto>> Handle(
            GetPurchaseReturnDetailsQuery request, CancellationToken cancellationToken)
        {
            bool hasId = request.PurchaseReturnId.HasValue && request.PurchaseReturnId.Value > 0;
            bool hasNo = !string.IsNullOrWhiteSpace(request.ReturnNumber);

            if (hasId == hasNo)
                return Result<PurchaseReturnFullDetailsDto>.Failure("يرجى تحديد إما رقم المعرف أو رقم إيصال المرتجع فقط.", 400);

            var details = await _repo.GetPurchaseReturnFullDetailsAsync(request.PurchaseReturnId, request.ReturnNumber, cancellationToken);
            if (details == null)
                return Result<PurchaseReturnFullDetailsDto>.Failure("مرتجع المشتريات المطلوب غير موجود.", 404);

            return Result<PurchaseReturnFullDetailsDto>.Success(details, 200, "تم جلب تفاصيل مرتجع المشتريات بنجاح.");
        }
    }
}
