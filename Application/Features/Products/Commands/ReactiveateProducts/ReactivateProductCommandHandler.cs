using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;

using MediatR;


namespace Application.Features.Products.Commands.ReactiveateProducts
{
    public class ReactivateProductCommandHandler : IRequestHandler<ReactivateProductCommand, Result<bool>>
    {
        private readonly IProductRepository _productRepo;
        private readonly ISupplierRepository _supplierRepo;
        private readonly IGenericRepository<Domain.Entities.TaxClass> _taxRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _currentUser;

        public ReactivateProductCommandHandler(
            IProductRepository productRepo,
            ISupplierRepository supplierRepo,
            IGenericRepository<Domain.Entities.TaxClass> taxRepo,
            IDateTimeProvider dateTime,
            ICurrentUserService currentUser)
        {
            _productRepo = productRepo;
            _supplierRepo = supplierRepo;
            _taxRepo = taxRepo;
            _dateTime = dateTime;
            _currentUser = currentUser;
        }

        public async Task<Result<bool>> Handle(ReactivateProductCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var product = await _productRepo.GetByIdAsync(request.ProductId);
            if (product == null)
                return Result<bool>.Failure("المنتج المطلوب غير موجود.", 404);

            if (product.IsActive)
                return Result<bool>.Failure("المنتج مفعّل بالفعل.", 409);

            // فحص صحة الروابط وتفرد الاسم (UQ_ProductName_Active)
            if (!await _productRepo.IsValidLeafCategoryAsync(product.CategoryId))
                return Result<bool>.Failure("لا يمكن تفعيل المنتج لأن القسم المرتبط به موقوف أو لم يعد قسماً نهائياً.", 400);

            if (!await _taxRepo.AnyAsync(t => t.TaxClassId == product.TaxClassId && t.IsActive))
                return Result<bool>.Failure("لا يمكن تفعيل المنتج لأن فئة الضريبة المرتبطة به موقوفة.", 400);

            if (product.SupplierId.HasValue && !await _supplierRepo.AnyAsync(s => s.SupplierId == product.SupplierId.Value && s.IsActive))
                return Result<bool>.Failure("لا يمكن تفعيل المنتج لأن المورد المرتبط به موقوف.", 400);

            bool duplicateName = await _productRepo.AnyAsync(
                p => p.ProductId != product.ProductId && p.Name == product.Name && p.IsActive);

            if (duplicateName)
                return Result<bool>.Failure("لا يمكن تفعيل المنتج لوجود منتج فعال آخر بنفس الاسم.", 409);

            product.IsActive = true;
            product.DeactivatedByUserId = null;
            product.DeactivatedDate = null;
            product.LastModified = _dateTime.Now;
            product.UserModified = adminId;

            await _productRepo.SaveChangesAsync();
            return Result<bool>.Success(true, 200, "تم إعادة تفعيل المنتج بنجاح.");
        }
    }
}
