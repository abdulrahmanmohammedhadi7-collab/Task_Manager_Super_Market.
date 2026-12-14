using System.Linq.Expressions;
using Application.Features.Categories.Commands.UpdateCategory;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Categories.Commands.UpdateCategory;

public class UpdateCategoryValidatorTests
{
    private readonly Mock<ICategoryRepository> _repoMock;
    private readonly UpdateCategoryValidator _validator;

    public UpdateCategoryValidatorTests()
    {
        _repoMock = new Mock<ICategoryRepository>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateCategoryValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق لتعديل قسم ببيانات صالحة
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        (await _validator.ValidateAsync(new UpdateCategoryCommand(5, "المشروبات", null))).IsValid.Should().BeTrue();
    }

    // يفحص منع القسم من أن يكون أباً لنفسه، ورفض الاسم المكرر في نفس المستوى، والقيم غير الصالحة
    [Fact]
    public async Task ValidateAsync_WhenSelfParentOrDuplicateOrInvalidFields_ShouldFail()
    {
        // القسم أب لنفسه
        var selfParent = await _validator.ValidateAsync(new UpdateCategoryCommand(5, "المشروبات", ParentCategoryId: 5));
        selfParent.IsValid.Should().BeFalse();
        selfParent.Errors.Should().Contain(e => e.ErrorMessage.Contains("أباً لنفسه"));

        // معرف غير صالح أو اسم قصير
        (await _validator.ValidateAsync(new UpdateCategoryCommand(0, "المشروبات", null))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateCategoryCommand(5, "أب", null))).IsValid.Should().BeFalse();

        // اسم مكرر لقسم آخر في نفس المستوى
        var other = new Category { CategoryId = 99, Name = "المشروبات", ParentCategoryId = 1 };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>()))
            .ReturnsAsync((Expression<Func<Category, bool>> pred) => pred.Compile()(other));
        (await _validator.ValidateAsync(new UpdateCategoryCommand(5, "المشروبات", 1))).IsValid.Should().BeFalse();
    }
}