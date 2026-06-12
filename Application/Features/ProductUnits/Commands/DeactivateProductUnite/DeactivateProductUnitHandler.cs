using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using FluentValidation;
using FluentValidation.Results;
using MediatR;


namespace Application.Features.ProductUnits.Commands.DeactivateProductUnite
{
    public class DeactivateProductUnitHandler : IRequestHandler<DeactivateProductUnitCommand, bool>
    {
        private readonly IProductUnitRepository _repo;
        private readonly ICurrentUserService _user;

        public DeactivateProductUnitHandler(IProductUnitRepository repo, IInventoryBalanceRepository inventoryRepo, ICurrentUserService user)
        { _repo = repo;  _user = user; }


        public DeactivateProductUnitHandler(IProductUnitRepository repo, ICurrentUserService user)
        { _repo = repo; _user = user; }

        public async Task<bool> Handle(DeactivateProductUnitCommand request, CancellationToken cancellationToken)
        {
            var unit = await _repo.GetByIdAsync(request.UnitId);
            if (unit == null) throw new NotFoundException(nameof(ProductUnit), request.UnitId);

            if (!unit.IsActive)
            {
                throw new BadRequestException(
                    "وحدة المنتج بالفعل معطلة."
                );
            }

            unit.IsActive = false;
            unit.DeactivatedByUserId = _user.UserId;
            unit.DeactivatedDate = DateTime.UtcNow;
            unit.LastModified = DateTime.UtcNow;
            unit.UserModified = _user.UserId;

            await _repo.UpdateAsync(unit);
            await _repo.SaveChangesAsync();

            return true;
        }
    }
}
