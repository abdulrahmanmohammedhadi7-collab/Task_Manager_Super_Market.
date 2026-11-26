using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.ExpenseCategories.Commands.DeactivateExpenseCategory
{
    public class DeactivateExpenseCategoryCommandHandler : IRequestHandler<DeactivateExpenseCategoryCommand, Result<bool>>
    {
        private readonly IGenericRepository<ExpenseCategory> _repo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public DeactivateExpenseCategoryCommandHandler(
            IGenericRepository<ExpenseCategory> repo,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _repo = repo;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(DeactivateExpenseCategoryCommand request, CancellationToken cancellationToken)
        {
            if (_user.UserId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var category = await _repo.GetTrackedAsync(c => c.ExpenseCategoryId == request.ExpenseCategoryId);
            if (category == null)
                return Result<bool>.Failure("فئة المصروف المطلوبة غير موجودة.", 404);

            if (!category.IsActive)
                return Result<bool>.Failure("فئة المصروف معطّلة مسبقاً.", 409);

            bool hasActiveChildren = await _repo.AnyAsync(
                c => c.ParentCategoryId == category.ExpenseCategoryId && c.IsActive);

            if (hasActiveChildren)
                return Result<bool>.Failure("لا يمكن تعطيل فئة مصروف تحتوي على فئات فرعية فعالة. عطّل الفئات الفرعية أولاً.", 409);

            DateTime now = _dateTime.Now;
            category.IsActive = false;
            category.DeactivatedByUserId = _user.UserId;
            category.DeactivatedDate = now;
            category.LastModified = now;
            category.UserModified = _user.UserId;

            await _repo.SaveChangesAsync();
            return Result<bool>.Success(true, 200, "تم تعطيل فئة المصروف بنجاح.");
        }
    }
}
