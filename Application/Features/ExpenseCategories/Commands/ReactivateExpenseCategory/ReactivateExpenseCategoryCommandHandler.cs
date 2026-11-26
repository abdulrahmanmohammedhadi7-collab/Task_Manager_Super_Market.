using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.ExpenseCategories.Commands.ReactivateExpenseCategory
{

    public class ReactivateExpenseCategoryCommandHandler : IRequestHandler<ReactivateExpenseCategoryCommand, Result<bool>>
    {
        private readonly IGenericRepository<ExpenseCategory> _repo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public ReactivateExpenseCategoryCommandHandler(
            IGenericRepository<ExpenseCategory> repo,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _repo = repo;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(ReactivateExpenseCategoryCommand request, CancellationToken cancellationToken)
        {
            if (_user.UserId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var category = await _repo.GetTrackedAsync(c => c.ExpenseCategoryId == request.ExpenseCategoryId);
            if (category == null)
                return Result<bool>.Failure("فئة المصروف المطلوبة غير موجودة.", 404);

            if (category.IsActive)
                return Result<bool>.Failure("فئة المصروف مفعّلة بالفعل.", 409);

            if (category.ParentCategoryId.HasValue)
            {
                bool parentActive = await _repo.AnyAsync(
                    c => c.ExpenseCategoryId == category.ParentCategoryId.Value && c.IsActive);

                if (!parentActive)
                    return Result<bool>.Failure("لا يمكن إعادة تفعيل هذه الفئة لأن الفئة الأب المرتبطة بها معطّلة حالياً.", 400);
            }

            category.IsActive = true;
            category.DeactivatedByUserId = null;
            category.DeactivatedDate = null;
            category.LastModified = _dateTime.Now;
            category.UserModified = _user.UserId;

            await _repo.SaveChangesAsync();
            return Result<bool>.Success(true, 200, "تم إعادة تفعيل فئة المصروف بنجاح.");
        }
    }
}
