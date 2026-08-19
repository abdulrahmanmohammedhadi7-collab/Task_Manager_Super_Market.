using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.Commands.CreateProducts
{
    public class CreateProductCommandHandler : IRequestHandler<CreateProductCommand, Result<int>>
    {
        private readonly IProductRepository _productRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly ISupplierRepository _supplierRepo;
        private readonly ITaxClassRepository _TaxRepo;

        public CreateProductCommandHandler(IProductRepository productRepo, ISupplierRepository supplier, ITaxClassRepository taxClass, ICurrentUserService currentUser)
        {
            _productRepo = productRepo;
            _currentUser = currentUser;
            _supplierRepo = supplier;
            _TaxRepo = taxClass;
        }

        public async Task<Result<int>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
        {
            if (!await _productRepo.IsValidLeafCategoryAsync(request.CategoryId))
                return Result<int>.Failure("القسم المختار غير صالح أو موقوف أو ليس قسماً نهائياً.");

            if (request.SupplierId.HasValue)
            {
                if (!await _supplierRepo.AnyAsync(c => c.SupplierId == request.SupplierId.Value && c.IsActive))

                    return Result<int>.Failure("المورد غير موجود أو موقوف.");
            }

            if (!await _TaxRepo.AnyAsync(t => t.TaxClassId == request.TaxClassId && t.IsActive))
                return Result<int>.Failure("فئة الضريبة غير موجودة أو موقوفة.");

            var adminId = _currentUser.UserId;

            var product = new Product
            {
                Name = request.Name.Trim(),
                CategoryId = request.CategoryId,
                SupplierId = request.SupplierId,
                BaseCurrencyId = 1,
                TaxClassId = request.TaxClassId,
                MinStockLevel = request.MinStockLevel,
                ImagePath = string.IsNullOrWhiteSpace(request.ImagePath) ? null : request.ImagePath.Trim(), 
                IsReturnable = request.IsReturnable,
                IsQuickItem = request.IsQuickItem,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _productRepo.AddAsync(product);
            await _productRepo.SaveChangesAsync();

            return Result<int>.Success(product.ProductId, 201);
        }
    } 
}
