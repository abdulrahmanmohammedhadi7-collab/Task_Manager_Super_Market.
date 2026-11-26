using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.Products.Commands.UpdateProducts
{
    public class UpdateProductCommandHandler : IRequestHandler<UpdateProductCommand, Result<bool>>
    {
        private readonly IProductRepository _productRepo;
        private readonly ISupplierRepository _supplierRepo;
        private readonly IGenericRepository<Domain.Entities.TaxClass> _taxRepo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _currentUser;

        public UpdateProductCommandHandler(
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

        public async Task<Result<bool>> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var product = await _productRepo.GetByIdAsync(request.ProductId);
            if (product == null)
                return Result<bool>.Failure("المنتج المطلوب غير موجود.", 404);

            if (!product.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل منتج معطّل. يرجى تفعيله أولاً.", 400);

            if (product.CategoryId != request.CategoryId && !await _productRepo.IsValidLeafCategoryAsync(request.CategoryId))
                return Result<bool>.Failure("القسم المختار غير صالح أو موقوف أو ليس قسماً نهائياً.", 400);

            if (request.SupplierId.HasValue && product.SupplierId != request.SupplierId)
            {
                if (!await _supplierRepo.AnyAsync(s => s.SupplierId == request.SupplierId.Value && s.IsActive))
                    return Result<bool>.Failure("المورد المحدد غير موجود أو موقوف.", 400);
            }

            if (product.TaxClassId != request.TaxClassId)
            {
                if (!await _taxRepo.AnyAsync(t => t.TaxClassId == request.TaxClassId && t.IsActive))
                    return Result<bool>.Failure("فئة الضريبة غير موجودة أو موقوفة.", 400);
            }

            product.Name = request.Name.Trim();
            product.CategoryId = request.CategoryId;
            product.SupplierId = request.SupplierId;
            product.TaxClassId = request.TaxClassId;
            product.MinStockLevel = request.MinStockLevel;
            product.ImagePath = string.IsNullOrWhiteSpace(request.ImagePath) ? null : request.ImagePath.Trim();
            product.IsReturnable = request.IsReturnable;
            product.IsQuickItem = request.IsQuickItem;
            product.LastModified = _dateTime.Now;
            product.UserModified = adminId;

            await _productRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم تعديل بيانات المنتج بنجاح.");
        }
    }
}
