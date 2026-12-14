using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Suppliers.Commands.UpdateSuppliers
{

    public class UpdateSupplierCommandHandler : IRequestHandler<UpdateSupplierCommand,Result<bool>>
    {
        private readonly ISupplierRepository _repository;
        private readonly ICurrentUserService _currentUserService;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IDateTimeProvider _dateTime;


        public UpdateSupplierCommandHandler(
            ISupplierRepository repository, IGenericRepository<Currency> currencyRepo,ICurrentUserService currentUserService, IDateTimeProvider dateTime )
        {
            _repository = repository;
            _currentUserService = currentUserService;
            _currencyRepo = currencyRepo;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(UpdateSupplierCommand request, CancellationToken cancellationToken)
        {
            if (_currentUserService.UserId <= 0)
                return Result<bool>.Failure("المستخدم غير مصرح له.", 403);

            var supplier = await _repository.GetByIdAsync(request.SupplierId);

            if (supplier == null)
                return Result<bool>.Failure("لا يمكن تعديل المورد لانه غير موجود", 404);

            if (!supplier.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل مورد معطل");

            bool isChangingCurrency = supplier.DefaultCurrencyId != request.DefaultCurrencyId;
            if (isChangingCurrency)
            {
                bool isCurrencyActive = await _currencyRepo.AnyAsync(c => c.CurrencyId == request.DefaultCurrencyId && c.IsActive);
                if (!isCurrencyActive)
                {
                    return Result<bool>.Failure("العملة المحدده غير موجودة او معطلة. يرجى اختيار عملة صالحة.", 404);
                }
            }


            supplier.Name = request.Name.Trim();
            supplier.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
            supplier.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
            supplier.DefaultCurrencyId = request.DefaultCurrencyId;
            supplier.LastModified = _dateTime.Now;
            supplier.UserModified = _currentUserService.UserId;


            await _repository.SaveChangesAsync(); 

            return Result<bool>.Success(true);
        }
    }
}
