using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;


namespace Application.Features.ProductUnits.Commands.DeactivateProductUnite
{
    public class DeactivateProductUnitHandler : IRequestHandler<DeactivateProductUnitCommand, ActionResponse>
    {
        private readonly IProductUnitRepository _repo;
        private readonly ICurrentUserService _user;

        public DeactivateProductUnitHandler(IProductUnitRepository repo, IInventoryBalanceRepository inventoryRepo, ICurrentUserService user)
        { _repo = repo;  _user = user; }


        public DeactivateProductUnitHandler(IProductUnitRepository repo, ICurrentUserService user)
        { _repo = repo; _user = user; }

        public async Task<ActionResponse> Handle(DeactivateProductUnitCommand request, CancellationToken cancellationToken)
        {
            var unit = await _repo.GetByIdAsync(request.UnitId);
            if (unit == null) throw new NotFoundException(nameof(ProductUnit), request.UnitId);

            if (!unit.IsActive)
            {
                return new ActionResponse
                {
                    Success = true,
                    WasAlreadyInRequestedState = true,
                    Message = " وحدة المنتج معطلة مسبقا ."
                };

            }

            unit.IsActive = false;
            unit.DeactivatedByUserId = _user.UserId;
            unit.DeactivatedDate = DateTime.UtcNow;
            unit.LastModified = DateTime.UtcNow;
            unit.UserModified = _user.UserId;

            await _repo.UpdateAsync(unit);
            await _repo.SaveChangesAsync();

            return new ActionResponse
            {
                Success = true,
                WasAlreadyInRequestedState = false,
                Message = "تم تعطيل وحدة المنتج."
            };

        }
    }
}
