using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;


namespace Application.Features.Suppliers.Commands.DeactivateSuppliers
{
    public class DeactivateSupplierCommandHandler : IRequestHandler<DeactivateSupplierCommand, Result<bool>>
    {
        private readonly ISupplierRepository _SupplierRepository;
        private readonly IProductRepository _productRepository;

        private readonly ICurrentUserService _currentUserService;

        public DeactivateSupplierCommandHandler(
            ISupplierRepository repository, IProductRepository productRepository,
            ICurrentUserService currentUserService)
        {
            _SupplierRepository = repository;
            _currentUserService = currentUserService;
            _productRepository = productRepository;
        }

        public async Task<Result<bool>> Handle(DeactivateSupplierCommand request, CancellationToken cancellationToken)
        {
            var supplier = await _SupplierRepository.GetByIdAsync(request.SupplierId);

            if (supplier == null)
                return Result<bool>.Failure("لا يمكن تعطيل المورد لانه غير موجود", 404);

            if (!supplier.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "المورد معطل مسبقا");

            bool hasActiveProducts = await _productRepository.AnyAsync(u => u.SupplierId == request.SupplierId && u.IsActive == true);
            if (hasActiveProducts)
                return Result<bool>.Failure("لا يمكن تعطيل المورد لارتباطه بمنتجات نشطة. قم بتعطيل المنتجات أو تغيير موردها أولاً.");

            bool hasOutstandingBalance = await _SupplierRepository.HasAnyOutstandingBalanceAsync(request.SupplierId);
            if (hasOutstandingBalance)
            {
                return Result<bool>.Failure("لا يمكن تعطيل المورد لأن رصيده المالي لا يساوي صفراً. يرجى تصفية الحساب أولاً.", 400);
            }


            supplier.IsActive = false;
            supplier.DeactivatedDate = DateTime.UtcNow;
            supplier.DeactivatedByUserId = _currentUserService.UserId;
            supplier.LastModified = DateTime.UtcNow;
            supplier.UserModified = _currentUserService.UserId;

            await _SupplierRepository.SaveChangesAsync();


            return Result<bool>.Success(true);
        }
    }
}
