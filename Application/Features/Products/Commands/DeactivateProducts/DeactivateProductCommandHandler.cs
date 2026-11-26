using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;

using MediatR;

namespace Application.Features.Products.Commands.DeactivateProducts
{
    public class DeactivateProductCommandHandler : IRequestHandler<DeactivateProductCommand, Result<bool>>
    {
        private readonly IProductRepository _productRepo;
        private readonly IGenericRepository<InventoryBalance> _balanceRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _currentUser;

        public DeactivateProductCommandHandler(
            IProductRepository productRepo,
            IGenericRepository<InventoryBalance> balanceRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService currentUser)
        {
            _productRepo = productRepo;
            _balanceRepo = balanceRepo;
            _dateTime = dateTime;
            _currentUser = currentUser;
        }

        public async Task<Result<bool>> Handle(DeactivateProductCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var product = await _productRepo.GetByIdAsync(request.ProductId);
            if (product == null)
                return Result<bool>.Failure("المنتج المطلوب غير موجود.", 404);

            if (!product.IsActive)
                return Result<bool>.Failure("المنتج معطّل مسبقاً.", 409);

            // حماية رأس المال في View_InventoryValuation: منع تعطيل منتج ما زال له رصيد مخزني!
            bool hasNonZeroStock = await _balanceRepo.AnyAsync(
                b => b.ProductId == product.ProductId && b.Quantity != 0m);

            if (hasNonZeroStock)
                return Result<bool>.Failure(
                    "لا يمكن تعطيل هذا المنتج لوجود كميات متوفرة منه في المخزون. يجب تصريفها أو تسويتها جردياً أولاً.", 409);

            DateTime now = _dateTime.Now;
            product.IsActive = false;
            product.DeactivatedByUserId = adminId;
            product.DeactivatedDate = now;
            product.LastModified = now;
            product.UserModified = adminId;

            await _productRepo.SaveChangesAsync();
            return Result<bool>.Success(true, 200, "تم تعطيل المنتج بنجاح.");
        }
    }
}
