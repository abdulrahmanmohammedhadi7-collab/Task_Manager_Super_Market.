using Application.Common.Models;
using Application.DTOs.TransferOrders;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.TransferOrders.Queries.GetTransferOrderDetails
{
    public class GetTransferOrderDetailsQueryHandler: IRequestHandler<GetTransferOrderDetailsQuery, Result<TransferOrderFullDetailsDto>>
    {
        private readonly ITransferOrderRepository _transferRepo;

        public GetTransferOrderDetailsQueryHandler(ITransferOrderRepository transferRepo)
        {
            _transferRepo = transferRepo;
        }

        public async Task<Result<TransferOrderFullDetailsDto>> Handle(GetTransferOrderDetailsQuery request,CancellationToken cancellationToken)
        {
            bool hasId = request.TransferId.HasValue && request.TransferId.Value > 0;
            bool hasNumber = !string.IsNullOrWhiteSpace(request.TransferNumber);

            // قاعدة XOR: تحديد طريقة بحث واحدة فقط
            if (hasId == hasNumber)
            {
                return Result<TransferOrderFullDetailsDto>.Failure(
                    "يرجى تحديد إما رقم المعرف (TransferId) أو رقم إذن التحويل (TransferNumber) للبحث، وليس كليهما معاً.", 400);
            }

            var details = await _transferRepo.GetTransferOrderFullDetailsAsync(
                request.TransferId,
                request.TransferNumber,
                cancellationToken);

            if (details == null)
                return Result<TransferOrderFullDetailsDto>.Failure("إذن التحويل المخزني المطلوب غير موجود.", 404);

            return Result<TransferOrderFullDetailsDto>.Success(details,200,"تم جلب تفاصيل إذن التحويل المخزني بنجاح.");
        }
    }
}
