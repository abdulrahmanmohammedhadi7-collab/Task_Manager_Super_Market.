using Application.Common.Models;
using Application.Interfaces;
using Application.Interfaces.Repositories;
using MediatR;


namespace Application.Features.Suppliers.Commands.DeactivateSuppliers
{
    public class DeactivateSupplierCommandHandler : IRequestHandler<DeactivateSupplierCommand, Result<bool>>
    {
        private readonly ISupplierRepository _repository;
        private readonly IProductRepository _productRepository;

        private readonly ICurrentUserService _currentUserService;

        public DeactivateSupplierCommandHandler(
            ISupplierRepository repository, IProductRepository productRepository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
            _productRepository = productRepository;
        }

        public async Task<Result<bool>> Handle(DeactivateSupplierCommand request, CancellationToken cancellationToken)
        {
            var supplier = await _repository.GetByIdAsync(request.SupplierId);

            if (supplier == null)
                return Result<bool>.Failure("لا يمكن تعطيل المورد لانه غير موجود", 404);

            if (!supplier.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "المورد معطل مسبقا");

            bool hasActiveProducts = await _productRepository.AnyAsync(u => u.SupplierId == request.SupplierId && u.IsActive == true);
            if (hasActiveProducts)
                return Result<bool>.Failure("لا يمكن تعطيل المورد لارتباطه بمنتجات نشطة. قم بتعطيل المنتجات أو تغيير موردها أولاً.");

            if (supplier.CurrentBalanceYer != 0 || supplier.CurrentBalanceSar != 0)
                return Result<bool>.Failure("لا يمكن تعطيل هذا المورد لأن حسابه غير مُصَفَّر. يرجى تسوية الأرصدة أولاً.");

            supplier.IsActive = false;
            supplier.DeactivatedDate = DateTime.UtcNow;
            supplier.DeactivatedByUserId = _currentUserService.UserId;

            await _repository.SaveChangesAsync();


            return Result<bool>.Success(true);
        }
    }
}
