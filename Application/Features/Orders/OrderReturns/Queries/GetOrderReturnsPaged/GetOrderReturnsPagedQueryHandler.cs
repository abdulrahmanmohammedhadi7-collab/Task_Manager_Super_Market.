using Application.Common.Models;
using Application.DTOs.Orders;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
using MediatR;

namespace Application.Features.Orders.OrderReturns.Queries.GetOrderReturnsPaged
{
    public class GetOrderReturnsPagedQueryHandler : IRequestHandler<GetOrderReturnsPagedQuery, Result<PagedResult<OrderReturnListItemDto>>>
    {
        private readonly IOrderQueries _orderRepo;
        private readonly ICurrentUserService _currentUser;

        public GetOrderReturnsPagedQueryHandler(
            IOrderQueries orderRepo,
            ICurrentUserService currentUser)
        {
            _orderRepo = orderRepo;
            _currentUser = currentUser;
        }

        public async Task<Result<PagedResult<OrderReturnListItemDto>>> Handle(GetOrderReturnsPagedQuery request, CancellationToken cancellationToken)
        {
            // 🛡️ 1. حماية التواريخ (مقارنة .Date)
            if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value.Date > request.ToDate.Value.Date)
            {
                return Result<PagedResult<OrderReturnListItemDto>>.Failure("تاريخ البداية يجب أن يكون قبل أو يساوي تاريخ النهاية.", 400);
            }

            if (_currentUser.UserId <= 0)
            {
                return Result<PagedResult<OrderReturnListItemDto>>.Failure("بيانات المستخدم غير صالحة.", 401);
            }

            // 🔒 2. تطبيق الصلاحيات الدقيقة (PBAC) من التوكن
            bool canViewAllOrders = _currentUser.HasPermission(PermissionCodes.ViewAllOrders);
            bool canViewInactiveOrders = _currentUser.HasPermission(PermissionCodes.ViewInactiveOrders);

            int? filterByCashierId = canViewAllOrders ? request.CashierUserId : _currentUser.UserId;
            bool? filterByIsActive = canViewInactiveOrders ? request.IsActive : true;

            var pagedReturns = await _orderRepo.GetOrderReturnsPagedAsync(
                searchTerm: request.SearchTerm,
                originalOrderId: request.OriginalOrderId,
                periodId: request.PeriodId,
                locationId: request.LocationId,
                customerId: request.CustomerId,
                refundStatusId: request.RefundStatusId,
                cashierUserId: filterByCashierId,
                fromDate: request.FromDate,
                toDate: request.ToDate,
                isActive: filterByIsActive,
                pageNumber: request.PageNumber,
                pageSize: request.PageSize,
                cancellationToken: cancellationToken
            );

            return Result<PagedResult<OrderReturnListItemDto>>.Success(
                pagedReturns,
                200,
                "تم جلب قائمة المرتجعات بنجاح.");
        }
    }
}