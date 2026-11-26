using Application.Common.Models;
using Application.DTOs.Orders;
using Application.Interfaces.Persistence;
using Domain.Constants;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Orders.OrderReturns.Queries.GetOrderReturnDetails
{
    public class GetOrderReturnDetailsQueryHandler : IRequestHandler<GetOrderReturnDetailsQuery, Result<OrderReturnFullDetailsDto>>
    {
        private readonly IOrderQueries _orderReturnRepo;
        private readonly ICurrentUserService _currentUser;

        public GetOrderReturnDetailsQueryHandler(IOrderQueries orderReturnRepo, ICurrentUserService currentUser)
        {
            _orderReturnRepo = orderReturnRepo;
            _currentUser = currentUser;
        }

        public async Task<Result<OrderReturnFullDetailsDto>> Handle(GetOrderReturnDetailsQuery request, CancellationToken cancellationToken)
        {
            bool hasId = request.ReturnId.HasValue && request.ReturnId.Value > 0;
            bool hasReturnNo = !string.IsNullOrWhiteSpace(request.ReturnNumber);

            // قاعدة XOR: يجب تحديد إما ReturnId أو ReturnNumber فقط
            if (hasId == hasReturnNo)
            {
                return Result<OrderReturnFullDetailsDto>.Failure(
                    "يرجى تحديد إما رقم المعرف (ReturnId) أو رقم إيصال المرتجع (ReturnNumber) للبحث، وليس كليهما معاً.", 400);
            }

            var returnDetails = await _orderReturnRepo.GetOrderReturnFullDetailsAsync(
                request.ReturnId,
                request.ReturnNumber,
                cancellationToken);

            if (returnDetails == null)
                return Result<OrderReturnFullDetailsDto>.Failure("إيصال مرتجع المبيعات المطلوب غير موجود.", 404);

            // 🔒 فحص الصلاحيات الدقيقة (PBAC) من التوكن
            bool canViewAllOrders = _currentUser.HasPermission(PermissionCodes.ViewAllOrders);
            bool canViewInactiveOrders = _currentUser.HasPermission(PermissionCodes.ViewInactiveOrders);
            bool canProcessReturns = _currentUser.HasPermission(PermissionCodes.CreateOrderReturn);

            // 1. حماية المرتجعات الملغاة
            if (!returnDetails.IsActive && !canViewInactiveOrders)
                return Result<OrderReturnFullDetailsDto>.Failure("إيصال مرتجع المبيعات المطلوب غير موجود.", 404);

            // 2. حماية إيصالات المرتجعات الخاصة بكاشيرين آخرين (منع تخمين ReturnId)
            if (!canViewAllOrders && returnDetails.CashierUserId != _currentUser.UserId)
            {
                bool allowedByReceiptScan = hasReturnNo && canProcessReturns;
                if (!allowedByReceiptScan)
                {
                    return Result<OrderReturnFullDetailsDto>.Failure("غير مصرح لك باستعراض تفاصيل إيصال المرتجع هذا.", 403);
                }
            }

            return Result<OrderReturnFullDetailsDto>.Success(returnDetails, 200, "تم جلب تفاصيل إيصال المرتجع بنجاح.");
        }
    }
}