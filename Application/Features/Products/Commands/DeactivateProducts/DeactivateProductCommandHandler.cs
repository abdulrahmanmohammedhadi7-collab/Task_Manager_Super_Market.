using Application.Common.Models;
using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;

using MediatR;

namespace Application.Features.Products.Commands.DeactivateProducts
{
    public class DeactivateProductCommandHandler : IRequestHandler<DeactivateProductCommand, Result<bool>>
    {
        private readonly IProductRepository _productRepo;
        private readonly IGenericRepository<InventoryBalance> _inventoryRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IGenericRepository<ProductUnit> _productUnitRepo;

        public DeactivateProductCommandHandler(  IProductRepository productRepo, IGenericRepository<InventoryBalance> inventoryRepo, IGenericRepository<ProductUnit> productUnitRepository,ICurrentUserService currentUser)
        {
            _productRepo = productRepo;
            _inventoryRepo = inventoryRepo;
            _currentUser = currentUser;
            _productUnitRepo = productUnitRepository;
        }

        public async Task<Result<bool>> Handle(DeactivateProductCommand request, CancellationToken cancellationToken)
        {

            var product = await _productRepo.GetByIdAsync(request.ProductId);

            if (product == null)
                return Result<bool>.Failure("لا يمكن تعطيل المنتج لانه غير موجود",404);

            if (!product.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "المنتج معطل مسبقا");

            bool HasPositiveBalance = await _inventoryRepo.AnyAsync(u => u.ProductId == request.ProductId && u.Quantity > 0);

            if (HasPositiveBalance) 
                return Result<bool>.Failure("لا يمكن إيقاف هذا المنتج لأن لديه رصيداً في المخازن. يرجى تصفير الرصيد أولاً.");

            product.IsActive = false;
            product.DeactivatedByUserId = _currentUser.UserId;
            product.DeactivatedDate = DateTime.UtcNow;

            product.LastModified = DateTime.UtcNow;
            product.UserModified = _currentUser.UserId;

            await _productRepo.UpdateAsync(product);


            var unitEntities = await _productUnitRepo.GetListTrackedAsync(u=> u.ProductId == request.ProductId && u.IsActive == true);

            foreach (var unit in unitEntities)
            {
                unit.IsActive = false;
                unit.DeactivatedByUserId = _currentUser.UserId;
                unit.DeactivatedDate = DateTime.UtcNow;
                unit.LastModified = DateTime.UtcNow;
                unit.UserModified = _currentUser.UserId;

                await _productUnitRepo.UpdateAsync(unit);
            }


            await _productRepo.SaveChangesAsync();

            return Result<bool>.Success(true);
        }
    }
}
