using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.ExpenseCategories.Commands.UpdateExpenseCategory
{
    public class UpdateExpenseCategoryCommandHandler : IRequestHandler<UpdateExpenseCategoryCommand, Result<bool>>
    {
        private readonly IGenericRepository<ExpenseCategory> _repo;
        private readonly IDateTimeProvider _dateTime;
        private readonly ICurrentUserService _user;

        public UpdateExpenseCategoryCommandHandler(
            IGenericRepository<ExpenseCategory> repo,
            IDateTimeProvider dateTime,
            ICurrentUserService user)
        {
            _repo = repo;
            _dateTime = dateTime;
            _user = user;
        }

        public async Task<Result<bool>> Handle(UpdateExpenseCategoryCommand request, CancellationToken cancellationToken)
        {
            if (_user.UserId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var category = await _repo.GetTrackedAsync(c => c.ExpenseCategoryId == request.ExpenseCategoryId);
            if (category == null)
                return Result<bool>.Failure("فئة المصروف المطلوبة غير موجودة.", 404);

            if (!category.IsActive)
                return Result<bool>.Failure("لا يمكن تعديل فئة مصروف معطّلة. يرجى تفعيلها أولاً.", 400);

            if (request.ParentCategoryId.HasValue && request.ParentCategoryId != category.ParentCategoryId)
            {
                // فحص فعالية الأب الجديد ومنع الحلقات الدائرية في الشجرة (ألا يكون الأب الجديد أحد أبناء هذه الفئة!)
                var allNodes = await _repo.GetAllAsync(
                    selector: c => new { c.ExpenseCategoryId, c.ParentCategoryId, c.IsActive });

                var map = allNodes.ToDictionary(c => c.ExpenseCategoryId);

                if (!map.TryGetValue(request.ParentCategoryId.Value, out var parentNode) || !parentNode.IsActive)
                    return Result<bool>.Failure("فئة المصروف الأب المحددة غير موجودة أو معطّلة.", 400);

                int? cursor = request.ParentCategoryId;
                var visited = new HashSet<int>();
                while (cursor.HasValue && visited.Add(cursor.Value) && map.TryGetValue(cursor.Value, out var node))
                {
                    if (cursor.Value == category.ExpenseCategoryId)
                        return Result<bool>.Failure("لا يمكن ربط فئة المصروف بأحد أبنائها (تكوين حلقة دائرية في الشجرة).", 400);

                    cursor = node.ParentCategoryId;
                }
            }

            category.Name = request.Name.Trim();
            category.ParentCategoryId = request.ParentCategoryId;
            category.IsTaxDeductible = request.IsTaxDeductible;
            category.LastModified = _dateTime.Now;
            category.UserModified = _user.UserId;


                await _repo.SaveChangesAsync();
         
            return Result<bool>.Success(true, 200, "تم تعديل فئة المصروف بنجاح.");
        }
    }
}
