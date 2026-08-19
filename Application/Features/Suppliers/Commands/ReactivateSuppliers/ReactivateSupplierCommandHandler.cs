using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Suppliers.Commands.ReactivateSuppliers
{

    public class ReactivateSupplierCommandHandler : IRequestHandler<ReactivateSupplierCommand, Result<bool>>
    {
        private readonly ISupplierRepository _repository;
        private readonly ICurrentUserService _currentUserService;

        public ReactivateSupplierCommandHandler(
            ISupplierRepository repository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
        }

        public async Task<Result<bool>> Handle(ReactivateSupplierCommand request, CancellationToken cancellationToken)
        {
            var supplier = await _repository.GetByIdAsync(request.SupplierId);

            if (supplier == null)
                return Result<bool>.Failure("لا يمكن تفعيل المورد لانه غير موجود", 404);

            if (supplier.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "المورد مفعل مسبقا");


            supplier.IsActive = true;
            supplier.LastModified = DateTime.UtcNow;
            supplier.UserModified = _currentUserService.UserId;

            supplier.DeactivatedByUserId = null;
            supplier.DeactivatedDate = null;

            await _repository.SaveChangesAsync();



            return Result<bool>.Success(true);
        }
    }
}
