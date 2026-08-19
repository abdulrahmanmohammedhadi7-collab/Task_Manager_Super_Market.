using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.DeactivateProductUnite
{
    public class DeactivateProductUnitHandler : IRequestHandler<DeactivateProductUnitCommand, Result<bool>>
    {
        private readonly IGenericRepository<ProductUnit> _repo;
        private readonly ICurrentUserService _user;

        public DeactivateProductUnitHandler(IGenericRepository<ProductUnit> repo, ICurrentUserService user)
        { _repo = repo;  _user = user; }

        public async Task<Result<bool>> Handle(DeactivateProductUnitCommand request, CancellationToken cancellationToken)
        {
            var unit = await _repo.GetByIdAsync(request.UnitId);

            if (unit == null)
                return Result<bool>.Failure("لا يمكن تعطيل وحدة المنتج لانها غير موجودة", 404);

            if (!unit.IsActive)
                return Result<bool>.SuccessWithNote(true,true,"وحدة المنتج معطله مسبقا");
            

            unit.IsActive = false;
            unit.DeactivatedByUserId = _user.UserId;
            unit.DeactivatedDate = DateTime.UtcNow;
            unit.LastModified = DateTime.UtcNow;
            unit.UserModified = _user.UserId;

            await _repo.SaveChangesAsync();

            return Result<bool>.Success(true);

        }
    }
}
