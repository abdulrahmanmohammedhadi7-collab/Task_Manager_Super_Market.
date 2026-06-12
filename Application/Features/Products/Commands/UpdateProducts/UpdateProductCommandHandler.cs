using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using MediatR;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
namespace Application.Features.Products.Commands.UpdateProducts
{
    public class UpdateProductCommandHandler : IRequestHandler<UpdateProductCommand, bool>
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

        public async Task<bool> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
        {
            var product = await _productRepo.GetByIdAsync(request.ProductId);

            if (product == null)
                throw new NotFoundException(nameof(Product), request.ProductId);

            if (!product.IsActive)
            {
                throw new BadRequestException("لا يمكن تعديل منتج معطل. قم بتفعيله أولاً.");
            }

            bool isLeaf = await _productRepo.IsValidLeafCategoryAsync(request.CategoryId);
            if (!isLeaf)
            {
                throw new BadRequestException("القسم المختار غير صالح أو موقوف أو ليس قسماً نهائياً.");
            }

            // 2. 🛡️ فحص المورد (إن وُجد)
            if (request.SupplierId.HasValue)
            {
                bool isSupplierActive = await _supplierRepo.AnyAsync(c => c.SupplierId == request.SupplierId.Value && c.IsActive);
                if (!isSupplierActive)
                    throw new BadRequestException(" المورد موقوف او غير موجود .");
            }

            // 3. 🛡️ فحص فئة الضريبة
            bool isTaxClassActive = await _TaxRepo.AnyAsync(c => c.TaxClassId == request.TaxClassId && c.IsActive);
            if (!isTaxClassActive)
                throw new BadRequestException("فئة الضريبة المختارة موقوفة أو غير موجودة.");


            product.Name = request.Name.Trim();
            product.CategoryId = request.CategoryId;
            product.SupplierId = request.SupplierId;
            product.TaxClassId = request.TaxClassId;
            product.MinStockLevel = request.MinStockLevel;
            product.ImagePath = request.ImagePath;
            product.IsReturnable = request.IsReturnable;
            product.IsQuickItem = request.IsQuickItem;

            product.LastModified = DateTime.UtcNow;
            product.UserModified = _currentUser.UserId;

            await _productRepo.UpdateAsync(product);
            await _productRepo.SaveChangesAsync();

            return true;
        }
    }
}
