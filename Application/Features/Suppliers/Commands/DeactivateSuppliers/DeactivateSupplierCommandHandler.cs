using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Suppliers.Commands.DeactivateSuppliers
{
    public class DeactivateSupplierCommandHandler : IRequestHandler<DeactivateSupplierCommand, Result<bool>>
    {
        private readonly ISupplierRepository _SupplierRepository;
        private readonly IProductRepository _productRepository;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _currentUserService;

        public DeactivateSupplierCommandHandler(
            ISupplierRepository repository, IProductRepository productRepository,
            ICurrentUserService currentUserService, IDateTimeProvider dateTime)
        {
            _SupplierRepository = repository;
            _currentUserService = currentUserService;
            _productRepository = productRepository;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(DeactivateSupplierCommand request, CancellationToken cancellationToken)
        {
            if (_currentUserService.UserId <= 0)
                return Result<bool>.Failure("المستخدم غير مصرح له.", 403);

            var supplier = await _SupplierRepository.GetByIdAsync(request.SupplierId);
            DateTime now = _dateTime.Now;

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
            supplier.DeactivatedDate = now;
            supplier.DeactivatedByUserId = _currentUserService.UserId;
            supplier.LastModified = now;
            supplier.UserModified = _currentUserService.UserId;

            await _SupplierRepository.SaveChangesAsync();


            return Result<bool>.Success(true);
        }
    }
}
