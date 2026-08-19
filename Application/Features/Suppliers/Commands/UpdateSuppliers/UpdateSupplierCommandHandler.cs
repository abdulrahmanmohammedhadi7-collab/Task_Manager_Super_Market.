using Application.Common.Models;
using Application.Interfaces;
using MediatR;
using System.Numerics;


namespace Application.Features.Suppliers.Commands.UpdateSuppliers
{

    public class UpdateSupplierCommandHandler : IRequestHandler<UpdateSupplierCommand,Result<bool>>
    {
        private readonly ISupplierRepository _repository;
        private readonly ICurrentUserService _currentUserService;

        public UpdateSupplierCommandHandler(
            ISupplierRepository repository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
        }

        public async Task<Result<bool>> Handle(UpdateSupplierCommand request, CancellationToken cancellationToken)
        {
            var supplier = await _repository.GetByIdAsync(request.SupplierId);

            if (supplier == null)
                return Result<bool>.Failure("لا يمكن تعديل المورد لانه غير موجود", 404);

            if (!supplier.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل مورد معطل");


            supplier.Name = request.Name;
            supplier.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
            supplier.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
            supplier.LastModified = DateTime.UtcNow;
            supplier.UserModified = _currentUserService.UserId;


            await _repository.SaveChangesAsync(); 

            return Result<bool>.Success(true);
        }
    }
}
