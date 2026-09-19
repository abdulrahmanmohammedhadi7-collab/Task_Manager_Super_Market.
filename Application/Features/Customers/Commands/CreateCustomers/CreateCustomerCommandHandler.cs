using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Customers.Commands.CreateCustomers
{

    public class CreateCustomerCommandHandler : IRequestHandler<CreateCustomerCommand,Result<int>>
    {
        private readonly ICustomerRepository _repo;
        private readonly ICurrentUserService _user; 


        public CreateCustomerCommandHandler(ICustomerRepository repo, ICurrentUserService user)
        {
            _repo = repo; _user = user;
        }

        public async Task<Result<int>> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
        {
        
            var customer = new Customer
            {
                Name = request.Name.Trim(),
                Phone = request.Phone.Trim(),
                DefaultCurrencyId = 1,
                CreditLimit = request.CreditLimit,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _user.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = _user.UserId
            };

            await _repo.AddAsync(customer);
            await _repo.SaveChangesAsync(); 

            return Result<int>.Success(customer.CustomerId);
        }
    }
}
