using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Customers.Commands.CreateCustomers
{

    public class CreateCustomerCommandHandler : IRequestHandler<CreateCustomerCommand,Result<int>>
    {
        private readonly ICustomerRepository _repo;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;



        public CreateCustomerCommandHandler(ICustomerRepository repo, ICurrentUserService user, IDateTimeProvider dateTime)
        {
            _repo = repo;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<int>> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
        {
            DateTime now = _dateTime.Now;

            var customer = new Customer
            {
                Name = request.Name.Trim(),
                Phone = request.Phone.Trim(),
                DefaultCurrencyId = 1,
                CreditLimit = request.CreditLimit,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = _user.UserId,
                LastModified = now,
                UserModified = _user.UserId
            };

            await _repo.AddAsync(customer);
            await _repo.SaveChangesAsync(); 

            return Result<int>.Success(customer.CustomerId);
        }
    }
}
