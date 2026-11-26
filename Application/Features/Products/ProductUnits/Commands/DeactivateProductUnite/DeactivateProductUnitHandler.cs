using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.DeactivateProductUnite
{

    public class DeactivateProductUnitCommandHandler : IRequestHandler<DeactivateProductUnitCommand, Result<bool>>
    {
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IProductRepository _productRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _currentUser;

        public DeactivateProductUnitCommandHandler(
            IGenericRepository<ProductUnit> unitRepo,
            IProductRepository productRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService currentUser)
        {
            _unitRepo = unitRepo;
            _productRepo = productRepo;
            _dateTime = dateTime;
            _currentUser = currentUser;
        }

        public async Task<Result<bool>> Handle(DeactivateProductUnitCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var unit = await _unitRepo.GetByIdAsync(request.UnitId);
            if (unit == null)
                return Result<bool>.Failure("وحدة المنتج المطلوبة غير موجودة.", 404);

            if (!unit.IsActive)
                return Result<bool>.Failure("وحدة المنتج معطّلة مسبقاً.", 409);

            // حماية حرجة: يُمنع تعطيل الوحدة الأساسية (PiecesPerUnit == 1) ما دام المنتج الأب فعالاً!
            if (unit.PiecesPerUnit == 1m)
            {
                bool productActive = await _productRepo.AnyAsync(p => p.ProductId == unit.ProductId && p.IsActive);
                if (productActive)
                    return Result<bool>.Failure(
                        "لا يمكن تعطيل الوحدة الأساسية (معامل 1) لمنتج فعال لأن تقييم المخزون والتكاليف تعتمد عليها. يمكنك تعطيل المنتج بالكامل.", 409);
            }

            DateTime now = _dateTime.Now;
            unit.IsActive = false;
            unit.DeactivatedByUserId = adminId;
            unit.DeactivatedDate = now;
            unit.LastModified = now;
            unit.UserModified = adminId;

            await _unitRepo.SaveChangesAsync();
            return Result<bool>.Success(true, 200, "تم تعطيل وحدة المنتج بنجاح.");
        }
    }
}
