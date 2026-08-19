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
        { _repo = repo; _user = user; }

        public async Task<Result<int>> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
        {
            var adminId = _user.UserId;

            var customer = new Customer
            {
                Name = request.Name.Trim(),
                Phone = request.Phone.Trim(),
                CreditLimitYer = request.CreditLimitYER,
                CreditLimitSar = request.CreditLimitSAR,


                OpeningBalanceYer = 0,
                OpeningBalanceSar = 0,
                CurrentBalanceYer = 0,
                CurrentBalanceSar = 0,

                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _repo.AddAsync(customer);
            await _repo.SaveChangesAsync(); 

            return Result<int>.Success(customer.CustomerId);
        }
    }
}
