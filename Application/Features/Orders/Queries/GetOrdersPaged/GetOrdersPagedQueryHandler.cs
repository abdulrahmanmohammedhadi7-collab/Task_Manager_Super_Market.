using Application.Common.Models;
using Application.DTOs.Orders;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
using MediatR;


namespace Application.Features.Orders.Queries.GetOrdersPaged
{
 
        public class GetOrdersPagedQueryHandler : IRequestHandler<GetOrdersPagedQuery, Result<PagedResult<OrderListItemDto>>>
        {
            private readonly IOrderQueries _orderRepo;
            private readonly ICurrentUserService _currentUser;

            public GetOrdersPagedQueryHandler(IOrderQueries orderRepo, ICurrentUserService currentUser)
            {
                _orderRepo = orderRepo;
                _currentUser = currentUser;
            }

            public async Task<Result<PagedResult<OrderListItemDto>>> Handle(GetOrdersPagedQuery request, CancellationToken cancellationToken)
            {
                // 1. حماية التواريخ (مقارنة .Date لتفادي مشاكل فروق الساعات في نفس اليوم)
                if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value.Date > request.ToDate.Value.Date)
                {
                    return Result<PagedResult<OrderListItemDto>>.Failure("تاريخ البداية (FromDate) يجب أن يكون قبل أو يساوي تاريخ النهاية (ToDate).", 400);
                }


                if (_currentUser.UserId <= 0)
                {
                return Result<PagedResult<OrderListItemDto>>.Failure("بيانات المستخدم غير صالحة.", 401);
                }

               // 2. تطبيق نظام الصلاحيات الدقيقة (PBAC) من التوكن
                  bool canViewAllOrders = _currentUser.HasPermission(PermissionCodes.ViewAllOrders);
                  bool canViewInactiveOrders = _currentUser.HasPermission(PermissionCodes.ViewInactiveOrders);

              // إذا كان يملك صلاحية رؤية الجميع -> نسمح له بفلتر الكاشير، وإلا نُجبره على فواتيره فقط
                 int? filterByCashierId = canViewAllOrders ? request.CashierUserId : _currentUser.UserId;

             // إذا كان يملك صلاحية رؤية الملغاة -> نسمح له بفلتر IsActive، وإلا نُجبره على الفعالة فقط
                bool? filterByIsActive = canViewInactiveOrders ? request.IsActive : true;

              var pagedOrders = await _orderRepo.GetOrdersPagedAsync(
                    searchTerm: request.SearchTerm,
                    periodId: request.PeriodId,
                    locationId: request.LocationId,
                    customerId: request.CustomerId,
                    paymentStatusId: request.PaymentStatusId,
                    cashierUserId: filterByCashierId,
                    fromDate: request.FromDate,
                    toDate: request.ToDate,
                    isActive: filterByIsActive,
                    pageNumber: request.PageNumber,
                    pageSize: request.PageSize,
                    cancellationToken: cancellationToken
                );



                return Result<PagedResult<OrderListItemDto>>.Success(
                    pagedOrders,
                    200,
                    "تم جلب قائمة فواتير المبيعات بنجاح.");
            }
        }
    }
