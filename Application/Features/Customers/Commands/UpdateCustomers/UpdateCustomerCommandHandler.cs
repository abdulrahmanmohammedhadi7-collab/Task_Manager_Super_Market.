using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Customers.Commands.UpdateCustomers
{
    public class UpdateCustomerCommandHandler : IRequestHandler<UpdateCustomerCommand, Result<bool>>
    {
        private readonly ICustomerRepository _repo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public UpdateCustomerCommandHandler(ICustomerRepository repo, ICurrentUserService user,IDateTimeProvider dateTime)
        { 
            _repo = repo;
            _user = user; 
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
        {
            var customer = await _repo.GetByIdAsync(request.CustomerId);

            if (customer == null)
                return Result<bool>.Failure("لا يمكن تعديل العميل لانه غير موجود", 404);

            if (!customer.IsActive)
             return Result<bool>.SuccessWithNote(true,wasAlreadyInState : true,"لا يمكن تعديل العميل لأنه معطّل. قم بتفعيله أولاً.");

          

            customer.Name = request.Name.Trim();
            customer.Phone = request.Phone.Trim();
            customer.CreditLimit = request.CreditLimit;
            customer.LastModified = _dateTime.Now;
            customer.UserModified = _user.UserId;

            await _repo.SaveChangesAsync(); 

            return Result<bool>.Success(true);
        }
    }
}
