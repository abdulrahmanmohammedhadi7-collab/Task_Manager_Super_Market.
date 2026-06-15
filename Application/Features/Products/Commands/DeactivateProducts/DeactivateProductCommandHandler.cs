using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace Application.Features.Products.Commands.DeactivateProducts
{
    public class DeactivateProductCommandHandler : IRequestHandler<DeactivateProductCommand, ActionResponse>
    {
        private readonly IProductRepository _productRepo;
        private readonly IInventoryBalanceRepository _inventoryRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IProductUnitRepository _productUnitRepo;

        public DeactivateProductCommandHandler(
            IProductRepository productRepo,
            IInventoryBalanceRepository inventoryRepo, IProductUnitRepository productUnitRepository,
            ICurrentUserService currentUser)
        {
            _productRepo = productRepo;
            _inventoryRepo = inventoryRepo;
            _currentUser = currentUser;
            _productUnitRepo = productUnitRepository;
        }

        public async Task<ActionResponse> Handle(DeactivateProductCommand request, CancellationToken cancellationToken)
        {

            var product = await _productRepo.GetByIdAsync(request.ProductId);

            if (product == null)
                throw new NotFoundException(nameof(Product), request.ProductId);

            if (!product.IsActive)
            {
                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = "المنتج معطل مسبقا ."
                };
            }

            bool hasBalance = await _inventoryRepo.HasPositiveBalanceAsync(request.ProductId);

            if (hasBalance)
            {
                throw new BadRequestException(
                    "لا يمكن إيقاف هذا المنتج لأن لديه رصيداً في المخازن. يرجى تصفير الرصيد أولاً."
                );
            }

            product.IsActive = false;
            product.DeactivatedByUserId = _currentUser.UserId;
            product.DeactivatedDate = DateTime.UtcNow;

            product.LastModified = DateTime.UtcNow;
            product.UserModified = _currentUser.UserId;

            await _productRepo.UpdateAsync(product);

            var unitEntities = await _productUnitRepo.GetUnitsByProductIdAndStatusToUpdateAsync(request.ProductId,true);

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

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم تعطيل المنتج بنجاح ."
            };
        }
    }
}
