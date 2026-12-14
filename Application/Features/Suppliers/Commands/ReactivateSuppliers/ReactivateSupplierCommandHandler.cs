using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Suppliers.Commands.ReactivateSuppliers
{

    public class ReactivateSupplierCommandHandler : IRequestHandler<ReactivateSupplierCommand, Result<bool>>
    {
        private readonly ISupplierRepository _supplierrepository;
        private readonly ICurrentUserService _currentUserService;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IDateTimeProvider _dateTime;


        public ReactivateSupplierCommandHandler(
            ISupplierRepository repository, IGenericRepository<Currency> currencyrepo,
            ICurrentUserService currentUserService,IDateTimeProvider dateTime)
        {
            _supplierrepository = repository;
            _currentUserService = currentUserService;
            _currencyRepo = currencyrepo;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(ReactivateSupplierCommand request, CancellationToken cancellationToken)
        {

            if (_currentUserService.UserId <= 0)
                return Result<bool>.Failure("المستخدم غير مصرح له.", 403);

            var supplier = await _supplierrepository.GetByIdAsync(request.SupplierId);

            if (supplier == null)
                return Result<bool>.Failure("لا يمكن تفعيل المورد لانه غير موجود", 404);

            if (supplier.IsActive)
                return Result<bool>.SuccessWithNote(true, true, "المورد مفعل مسبقا");

            if (!await _currencyRepo.AnyAsync(u => u.CurrencyId == supplier.DefaultCurrencyId && u.IsActive == true))
                return Result<bool>.Failure("لا يمكن تفعيل المورد لأن العملة الافتراضية المرتبطة به معطلة.");

            supplier.IsActive = true;
            supplier.LastModified = _dateTime.Now;
            supplier.UserModified = _currentUserService.UserId;

            supplier.DeactivatedByUserId = null;
            supplier.DeactivatedDate = null;

            await _supplierrepository.SaveChangesAsync();


            return Result<bool>.Success(true);
        }
    }
}
