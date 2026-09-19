

using Application.Common.Models;
using Application.Interfaces;
using MediatR;

namespace Application.Features.TaxClass.Commands.UpdateTaxClass
{
    public class UpdateTaxClassHandler : IRequestHandler<UpdateTaxClassCommand, Result<bool>>
    {
        protected readonly IGenericRepository<Domain.Entities.TaxClass> _TaxClassrepo;
        protected readonly ICurrentUserService   _currentUser;


        public UpdateTaxClassHandler(IGenericRepository<Domain.Entities.TaxClass> taxClass, ICurrentUserService currentUser)
        {
            _TaxClassrepo = taxClass;
            _currentUser = currentUser;
        }

        public async Task<Result<bool>> Handle(UpdateTaxClassCommand request, CancellationToken cancellationToken)
        {
           var taxClass = await _TaxClassrepo.GetByIdAsync(request.TaxClassId);

            if (taxClass == null)
                return Result<bool>.Failure("فئة الضريبه غير موجودة", 404);
            
            if (!taxClass.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل فئة معطلة. قم بتفعيلها أولاً.", 400);

            taxClass.ClassName = request.ClassName.Trim();
            taxClass.CalculationType = request.CalculationType.ToUpper();
            taxClass.DefaultRate = request.DefaultRate;
            taxClass.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            taxClass.LastModified = DateTime.UtcNow;
            taxClass.UserModified = _currentUser.UserId;


            await _TaxClassrepo.SaveChangesAsync();
            return Result<bool>.Success(true);


        }
    }
}
