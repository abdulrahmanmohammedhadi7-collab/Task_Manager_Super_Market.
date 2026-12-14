using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Customers.Commands.ReactivateCustomers
{
    public class ReactivateCustomerCommandHandler : IRequestHandler<ReactivateCustomerCommand, Result<bool>>
    {
        private readonly ICustomerRepository _repo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public ReactivateCustomerCommandHandler(ICustomerRepository repo, ICurrentUserService user, IDateTimeProvider dateTime)
        { _repo = repo; _user = user; _dateTime = dateTime; }

        public async Task<Result<bool>> Handle(ReactivateCustomerCommand request, CancellationToken cancellationToken)
        {
            if (request.CustomerId <= 0)
                return Result<bool>.Failure("معرف العميل غير صالح", 400);


            var customer = await _repo.GetByIdAsync(request.CustomerId);

            if (customer == null)
              return  Result<bool>.Failure("لا يمكن تفعيل العميل لانه غير موجود", 404);

            if (customer.IsActive)
                return Result<bool>.SuccessWithNote(true, wasAlreadyInState: true, "العميل مفعل مسبقا");


            customer.IsActive = true;
            customer.DeactivatedByUserId = null;
            customer.DeactivatedDate = null;
            customer.LastModified = _dateTime.Now;
            customer.UserModified = _user.UserId;

            await _repo.SaveChangesAsync();


            return Result<bool>.Success(true);
        }
    }
}
