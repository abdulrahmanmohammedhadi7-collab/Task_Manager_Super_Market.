using Application.Common.Models;
using Application.DTOs.Orders;
using Application.Features.Orders.Queries.GetOrderById;
using Application.Interfaces.Persistence;
using Domain.Constants;
using MediatR;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Orders.Queries.GetOrderDetails;

public class GetOrderDetailsQueryHandler : IRequestHandler<GetOrderDetailsQuery, Result<OrderFullDetailsDto>>
{
    private readonly IOrderQueries _orderRepo;
    private readonly ICurrentUserService _currentUser;


    public GetOrderDetailsQueryHandler(IOrderQueries orderRepo, ICurrentUserService currentUser)
    {
        _orderRepo = orderRepo;
        _currentUser = currentUser;
    }

    public async Task<Result<OrderFullDetailsDto>> Handle(GetOrderDetailsQuery request, CancellationToken cancellationToken)
    {
        bool hasId = request.OrderId.HasValue && request.OrderId.Value > 0;
        bool hasReceipt = !string.IsNullOrWhiteSpace(request.ReceiptNumber);

        // يجب تحديد طريقة بحث واحدة فقط (إما OrderId أو ReceiptNumber)
        if (hasId == hasReceipt)
        {
            return Result<OrderFullDetailsDto>.Failure(
                "يرجى تحديد إما رقم المعرف (OrderId) أو رقم الفاتورة المطبوع (ReceiptNumber) للبحث، وليس كليهما معاً.", 400);
        }

        var orderDetails = await _orderRepo.GetOrderFullDetailsAsync(request.OrderId, request.ReceiptNumber, cancellationToken);

        if (orderDetails == null)
            return Result<OrderFullDetailsDto>.Failure("فاتورة المبيعات المطلوبة غير موجودة.", 404);

        // 🔒 فحص الصلاحيات الدقيقة من التوكن
        bool canViewAllOrders = _currentUser.HasPermission(PermissionCodes.ViewAllOrders);
        bool canViewInactiveOrders = _currentUser.HasPermission(PermissionCodes.ViewInactiveOrders);
        bool canProcessReturns = _currentUser.HasPermission(PermissionCodes.CreateOrderReturn);

        // 1. حماية الفواتير الملغاة
        if (!orderDetails.IsActive && !canViewInactiveOrders)
            return Result<OrderFullDetailsDto>.Failure("فاتورة المبيعات المطلوبة غير موجودة.", 404);

        // 2. حماية تفاصيل فواتير الآخرين:
        // إذا لم يكن يملك صلاحية رؤية كل الفواتير، وكانت الفاتورة لكاشير آخر:
        if (!canViewAllOrders && orderDetails.CashierUserId != _currentUser.UserId)
        {
            // نسمح له فقط إذا كان يبحث برقم الإيصال الورقي ولديه صلاحية عمل مرتجع
            bool allowedForReturnScan = hasReceipt && canProcessReturns;
            if (!allowedForReturnScan)
            {
                return Result<OrderFullDetailsDto>.Failure("غير مصرح لك باستعراض تفاصيل هذه الفاتورة.", 403);
            }
        }


        return Result<OrderFullDetailsDto>.Success(orderDetails, 200, "تم جلب تفاصيل الفاتورة بنجاح.");
    }
}
