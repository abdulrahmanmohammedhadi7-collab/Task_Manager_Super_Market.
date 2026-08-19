using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using MediatR;

namespace Application.Features.Products.Commands.UpdateProducts
{
    public class UpdateProductCommandHandler : IRequestHandler<UpdateProductCommand, Result<bool>>
    {
        private readonly IProductRepository _productRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly ISupplierRepository _supplierRepo;
        private readonly ITaxClassRepository _TaxRepo;

        public UpdateProductCommandHandler(IProductRepository productRepo,ISupplierRepository supplier,ITaxClassRepository taxClass, ICurrentUserService currentUser)
        {
            _productRepo = productRepo;
            _currentUser = currentUser;
            _supplierRepo = supplier;
            _TaxRepo = taxClass;
        }

        public async Task<Result<bool>> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
        {
            var product = await _productRepo.GetByIdAsync(request.ProductId);

            if (product == null)
                return Result<bool>.Failure("لا يمكن تعديل المنتج لانه غير موجود", 404);

            if (!product.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل منتج معطل. قم بتفعيله أولاً.");

            bool isChangingCategory = product.CategoryId != request.CategoryId;
            bool isChangingSupplier = product.SupplierId != request.SupplierId;
            bool isChangingTaxClass = product.TaxClassId != request.TaxClassId;

            if (isChangingCategory)
            {
                if (!await _productRepo.IsValidLeafCategoryAsync(request.CategoryId))
                    return Result<bool>.Failure("القسم المختار غير صالح أو موقوف أو ليس قسماً نهائياً.");
            }

            // 2. 🛡️ فحص المورد (إن وُجد)
            if (isChangingSupplier && request.SupplierId.HasValue)
            {
                if (!await _supplierRepo.AnyAsync(c => c.SupplierId == request.SupplierId.Value && c.IsActive))            
                    return Result<bool>.Failure(" المورد موقوف او غير موجود .",404);
            }

            // 3. 🛡️ فحص فئة الضريبة
            if (isChangingTaxClass)
            {
                if (!await _TaxRepo.AnyAsync(c => c.TaxClassId == request.TaxClassId && c.IsActive))
                    return Result<bool>.Failure("فئة الضريبة المختارة موقوفة أو غير موجودة.",404);
            }

            product.Name = request.Name.Trim();
            product.CategoryId = request.CategoryId;
            product.SupplierId = request.SupplierId;
            product.TaxClassId = request.TaxClassId;
            product.MinStockLevel = request.MinStockLevel;
            product.ImagePath = string.IsNullOrWhiteSpace(request.ImagePath) ? null : request.ImagePath.Trim();
            product.IsReturnable = request.IsReturnable;
            product.IsQuickItem = request.IsQuickItem;

            product.LastModified = DateTime.UtcNow;
            product.UserModified = _currentUser.UserId;

            await _productRepo.SaveChangesAsync();

            return Result<bool>.Success(true); 

        }
    }
}
