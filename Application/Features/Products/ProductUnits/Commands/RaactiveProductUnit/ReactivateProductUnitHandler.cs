using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.RaactiveProductUnit
{

    public class ReactivateProductUnitCommandHandler : IRequestHandler<ReactivateProductUnitCommand, Result<bool>>
    {
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IProductRepository _productRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _currentUser;

        public ReactivateProductUnitCommandHandler(
            IGenericRepository<ProductUnit> unitRepo,
            IProductRepository productRepo,
            IGenericRepository<Currency> currencyRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService currentUser)
        {
            _unitRepo = unitRepo;
            _productRepo = productRepo;
            _currencyRepo = currencyRepo;
            _dateTime = dateTime;
            _currentUser = currentUser;
        }

        public async Task<Result<bool>> Handle(ReactivateProductUnitCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var unit = await _unitRepo.GetByIdAsync(request.UnitId);
            if (unit == null)
                return Result<bool>.Failure("وحدة المنتج المطلوبة غير موجودة.", 404);

            if (unit.IsActive)
                return Result<bool>.Failure("وحدة المنتج مفعّلة بالفعل.", 409);

            if (!await _productRepo.AnyAsync(p => p.ProductId == unit.ProductId && p.IsActive))
                return Result<bool>.Failure("لا يمكن تفعيل الوحدة لأن المنتج الأب معطّل حالياً.", 400);

            if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == unit.CurrencyId && c.IsActive))
                return Result<bool>.Failure("لا يمكن تفعيل الوحدة لأن العملة المرتبطة بها معطّلة حالياً.", 400);

            // حماية الفهارس الفريدة الثلاثة قبل التفعيل
            if (await _unitRepo.AnyAsync(u => u.UnitId != unit.UnitId && u.Barcode == unit.Barcode && u.IsActive))
                return Result<bool>.Failure("لا يمكن تفعيل الوحدة لوجود وحدة فعالة أخرى تحمل نفس الباركود.", 409);

            if (await _unitRepo.AnyAsync(u => u.UnitId != unit.UnitId && u.ProductId == unit.ProductId && u.UnitName == unit.UnitName && u.IsActive))
                return Result<bool>.Failure("لا يمكن تفعيل الوحدة لوجود وحدة فعالة أخرى بنفس الاسم لنفس المنتج.", 409);

            if (unit.PiecesPerUnit == 1m && await _unitRepo.AnyAsync(u => u.UnitId != unit.UnitId && u.ProductId == unit.ProductId && u.PiecesPerUnit == 1m && u.IsActive))
                return Result<bool>.Failure("لا يمكن تفعيل هذه الوحدة لأن للمنتج وحدة أساسية (معامل 1) فعالة حالياً.", 409);

            unit.IsActive = true;
            unit.DeactivatedByUserId = null;
            unit.DeactivatedDate = null;
            unit.LastModified = _dateTime.Now;
            unit.UserModified = adminId;

            await _unitRepo.SaveChangesAsync();
            return Result<bool>.Success(true, 200, "تم إعادة تفعيل وحدة المنتج بنجاح.");
        }
    }
}
