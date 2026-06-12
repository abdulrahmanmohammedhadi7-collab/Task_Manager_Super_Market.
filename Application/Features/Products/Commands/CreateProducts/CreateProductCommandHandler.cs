using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;


namespace Application.Features.Products.Commands.CreateProducts
{
    public class CreateProductCommandHandler : IRequestHandler<CreateProductCommand, int>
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

        public async Task<int> Handle(CreateProductCommand request, CancellationToken cancellationToken)
        {
            if (!await _productRepo.IsValidLeafCategoryAsync(request.CategoryId))
                throw new BadRequestException("القسم المختار غير صالح أو موقوف أو ليس قسماً نهائياً.");

            if (request.SupplierId.HasValue)
            {
                bool isSupplierActive = await _supplierRepo.AnyAsync(c => c.SupplierId == request.SupplierId.Value && c.IsActive);

                if (!isSupplierActive)
                    throw new BadRequestException("المورد غير موجود أو موقوف.");
            }

            bool isTaxClassActive = await _TaxRepo.AnyAsync(t => t.TaxClassId == request.TaxClassId && t.IsActive);

            if (!isTaxClassActive)
                throw new BadRequestException("فئة الضريبة غير موجودة أو موقوفة.");

            var adminId = _currentUser.UserId;

            var product = new Product
            {
                Name = request.Name.Trim(),
                CategoryId = request.CategoryId,
                SupplierId = request.SupplierId,
                BaseCurrencyId = 1,
                TaxClassId = request.TaxClassId,
                MinStockLevel = request.MinStockLevel,
                ImagePath = request.ImagePath,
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

            return product.ProductId;
        }
    }
}
