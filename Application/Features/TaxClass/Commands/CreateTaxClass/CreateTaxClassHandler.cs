using Application.Common.Models;
using Application.Interfaces;
using MediatR;

namespace Application.Features.TaxClass.Commands.CreateTaxClass
{
    public class CreateTaxClassHandler : IRequestHandler<CreateTaxClassCommand, Result<int>>
    {
        private readonly IGenericRepository<Domain.Entities.TaxClass> _taxclassRepo;
        private readonly ICurrentUserService _currentUser;

        public CreateTaxClassHandler(IGenericRepository<Domain.Entities.TaxClass> repo, ICurrentUserService currentUser)
        {
            _taxclassRepo = repo;
            _currentUser = currentUser;
        }

        public async Task<Result<int>> Handle(CreateTaxClassCommand request, CancellationToken cancellationToken)
        {
            var adminId = _currentUser.UserId;

            var taxCalss = new Domain.Entities.TaxClass
            {
                ClassName = request.ClassName.Trim(),
                CalculationType = request.CalculationType.ToUpper(),
                DefaultRate = request.DefaultRate,
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _taxclassRepo.AddAsync(taxCalss);
            await _taxclassRepo.SaveChangesAsync();

            return Result<int>.Success(taxCalss.TaxClassId, 201);


        }
    }
}
