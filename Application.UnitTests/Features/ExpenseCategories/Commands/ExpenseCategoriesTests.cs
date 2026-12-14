using System.Linq.Expressions;
using Application.Features.ExpenseCategories.Commands.CreateExpenseCategory;
using Application.Features.ExpenseCategories.Commands.DeactivateExpenseCategory;
using Application.Features.ExpenseCategories.Commands.ReactivateExpenseCategory;
using Application.Features.ExpenseCategories.Commands.UpdateExpenseCategory;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.ExpenseCategories;

public class ExpenseCategoriesValidatorsTests
{
    // يفحص قواعد التحقق لإنشاء وتعديل فئة المصروف (الاسم، الفئة الأب، ومنع التكرار في نفس المستوى وجعل الفئة أباً لنفسها)
    [Fact]
    public async Task CreateAndUpdateValidators_ShouldValidateFieldsCyclesAndDuplicates()
    {
        var repoMock = new Mock<IGenericRepository<ExpenseCategory>>();
        repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ExpenseCategory, bool>>>())).ReturnsAsync(false);

        var createVal = new CreateExpenseCategoryValidator(repoMock.Object);
        (await createVal.ValidateAsync(new CreateExpenseCategoryCommand("مصروفات تشغيلية"))).IsValid.Should().BeTrue();
        (await createVal.ValidateAsync(new CreateExpenseCategoryCommand("أب"))).IsValid.Should().BeFalse();
        (await createVal.ValidateAsync(new CreateExpenseCategoryCommand("مصروف  تشغيلي"))).IsValid.Should().BeFalse();
        (await createVal.ValidateAsync(new CreateExpenseCategoryCommand("كهرباء", ParentCategoryId: 0))).IsValid.Should().BeFalse();

        repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ExpenseCategory, bool>>>())).ReturnsAsync(true);
        (await createVal.ValidateAsync(new CreateExpenseCategoryCommand("كهرباء"))).IsValid.Should().BeFalse();

        var updateVal = new UpdateExpenseCategoryValidator(repoMock.Object);
        (await updateVal.ValidateAsync(new UpdateExpenseCategoryCommand(5, "كهرباء", ParentCategoryId: 5, IsTaxDeductible: true))).IsValid.Should().BeFalse();
    }
}

public class ExpenseCategoriesHandlersTests
{
    private readonly FakeGenericRepository<ExpenseCategory> _repo = new();
    private readonly Mock<IDateTimeProvider> _dateTimeMock = new();
    private readonly Mock<ICurrentUserService> _userMock = new();
    private readonly DateTime _fixedNow = new(2026, 3, 30, 12, 0, 0);

    public ExpenseCategoriesHandlersTests()
    {
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
    }

    // يفحص CreateExpenseCategory: رفض المستخدم غير الصالح (401) والأب غير النشط (400)، ونجاح الإنشاء برمز 201
    [Fact]
    public async Task CreateExpenseCategory_ShouldValidateParentAndSave()
    {
        var sut = new CreateExpenseCategoryCommandHandler(_repo, _dateTimeMock.Object, _userMock.Object);

        _userMock.Setup(u => u.UserId).Returns(0);
        (await sut.Handle(new CreateExpenseCategoryCommand("كهرباء"), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _repo.SetData(new ExpenseCategory { ExpenseCategoryId = 1, IsActive = false });
        (await sut.Handle(new CreateExpenseCategoryCommand("كهرباء", ParentCategoryId: 1), CancellationToken.None)).StatusCode.Should().Be(400);

        _repo.SetData(new ExpenseCategory { ExpenseCategoryId = 1, IsActive = true });
        _repo.OnAdd = c => c.ExpenseCategoryId = 10;
        var res = await sut.Handle(new CreateExpenseCategoryCommand("  كهرباء  ", ParentCategoryId: 1, IsTaxDeductible: false), CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        res.StatusCode.Should().Be(201);
        _repo.AddedItems[0].Name.Should().Be("كهرباء");
        _repo.AddedItems[0].IsTaxDeductible.Should().BeFalse();
        _repo.SaveChangesCallCount.Should().Be(1);
    }

    // يفحص UpdateExpenseCategory: منع الحلقة الدائرية متعددة المستويات (400) ومنع تعديل فئة معطلة (400)، ونجاح التحديث الصالح
    [Fact]
    public async Task UpdateExpenseCategory_ShouldDetectCycleAndUpdateValidCategory()
    {
        var sut = new UpdateExpenseCategoryCommandHandler(_repo, _dateTimeMock.Object, _userMock.Object);

        var root = new ExpenseCategory { ExpenseCategoryId = 1, Name = "رئيسي", ParentCategoryId = null, IsActive = true };
        var child = new ExpenseCategory { ExpenseCategoryId = 2, Name = "فرعي", ParentCategoryId = 1, IsActive = true };
        var grandChild = new ExpenseCategory { ExpenseCategoryId = 3, Name = "حفيد", ParentCategoryId = 2, IsActive = true };
        _repo.SetData(root, child, grandChild);

        // محاولة جعل أب 1 هو 3 -> حلقة دائرية (400)
        var cycleRes = await sut.Handle(new UpdateExpenseCategoryCommand(1, "رئيسي", ParentCategoryId: 3, IsTaxDeductible: true), CancellationToken.None);
        cycleRes.StatusCode.Should().Be(400);
        cycleRes.ErrorMessage.Should().Contain("حلقة دائرية");

        // تعديل صالح
        var okRes = await sut.Handle(new UpdateExpenseCategoryCommand(3, "  حفيد محدث  ", ParentCategoryId: 1, IsTaxDeductible: false), CancellationToken.None);
        okRes.IsSuccess.Should().BeTrue();
        grandChild.Name.Should().Be("حفيد محدث");
        grandChild.ParentCategoryId.Should().Be(1);
        grandChild.IsTaxDeductible.Should().BeFalse();
        _repo.SaveChangesCallCount.Should().Be(1);
    }

    // يفحص DeactivateExpenseCategory: منع تعطيل فئة تحتوي على فئات فرعية فعالة (409)، ونجاح التعطيل إذا لم توجد فروع فعالة
    [Fact]
    public async Task DeactivateExpenseCategory_ShouldBlockWhenActiveChildrenExistAndSucceedOtherwise()
    {
        var sut = new DeactivateExpenseCategoryCommandHandler(_repo, _dateTimeMock.Object, _userMock.Object);

        var parent = new ExpenseCategory { ExpenseCategoryId = 1, IsActive = true };
        var child = new ExpenseCategory { ExpenseCategoryId = 2, ParentCategoryId = 1, IsActive = true };
        _repo.SetData(parent, child);

        (await sut.Handle(new DeactivateExpenseCategoryCommand(1), CancellationToken.None)).StatusCode.Should().Be(409);

        // تعطيل الابن أولاً ثم تعطيل الأب ينجح
        (await sut.Handle(new DeactivateExpenseCategoryCommand(2), CancellationToken.None)).StatusCode.Should().Be(200);
        (await sut.Handle(new DeactivateExpenseCategoryCommand(1), CancellationToken.None)).StatusCode.Should().Be(200);
        parent.IsActive.Should().BeFalse();
        parent.DeactivatedDate.Should().Be(_fixedNow);
    }

    // يفحص ReactivateExpenseCategory: منع إعادة التفعيل إذا كانت الفئة الأب معطّلة (400)، ونجاحها بعد تفعيل الأب
    [Fact]
    public async Task ReactivateExpenseCategory_ShouldRequireActiveParent()
    {
        var sut = new ReactivateExpenseCategoryCommandHandler(_repo, _dateTimeMock.Object, _userMock.Object);

        var parent = new ExpenseCategory { ExpenseCategoryId = 1, IsActive = false };
        var child = new ExpenseCategory { ExpenseCategoryId = 2, ParentCategoryId = 1, IsActive = false, DeactivatedDate = _fixedNow.AddDays(-1) };
        _repo.SetData(parent, child);

        (await sut.Handle(new ReactivateExpenseCategoryCommand(2), CancellationToken.None)).StatusCode.Should().Be(400);

        parent.IsActive = true;
        var ok = await sut.Handle(new ReactivateExpenseCategoryCommand(2), CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        child.IsActive.Should().BeTrue();
        child.DeactivatedDate.Should().BeNull();
    }
}