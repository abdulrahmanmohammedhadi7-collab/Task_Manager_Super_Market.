using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.ExpenseCategories.Commands.CreateExpenseCategory
{
    public class CreateExpenseCategoryCommandHandler : IRequestHandler<CreateExpenseCategoryCommand, Result<int>>
    {
        private readonly IGenericRepository<ExpenseCategory> _repo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public CreateExpenseCategoryCommandHandler(
            IGenericRepository<ExpenseCategory> repo,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _repo = repo;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<int>> Handle(CreateExpenseCategoryCommand request, CancellationToken cancellationToken)
        {
            if (_user.UserId <= 0)
                return Result<int>.Failure("بيانات المستخدم غير صالحة.", 401);

            if (request.ParentCategoryId.HasValue)
            {
                bool parentActive = await _repo.AnyAsync(
                    c => c.ExpenseCategoryId == request.ParentCategoryId.Value && c.IsActive == true);

                if (!parentActive)
                    return Result<int>.Failure("فئة المصروف الأب المحددة غير موجودة أو معطّلة.", 400);
            }

            DateTime now = _dateTime.Now;

            var category = new ExpenseCategory
            {
                Name = request.Name.Trim(),
                ParentCategoryId = request.ParentCategoryId,
                IsTaxDeductible = request.IsTaxDeductible,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = _user.UserId,
                LastModified = now,
                UserModified = _user.UserId
            };

                await _repo.AddAsync(category);
                await _repo.SaveChangesAsync();
            
            return Result<int>.Success(category.ExpenseCategoryId, 201, "تم إنشاء فئة المصروف بنجاح.");
        }
    }
}
