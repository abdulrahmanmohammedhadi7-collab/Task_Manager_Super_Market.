using System.Linq.Expressions;
using Application.Features.Categories.Commands.CreateCategory;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Categories.Commands.CreateCategory;

public class CreateCategoryValidatorTests
{
    private readonly Mock<ICategoryRepository> _repoMock;
    private readonly CreateCategoryValidator _validator;

    public CreateCategoryValidatorTests()
    {
        _repoMock = new Mock<ICategoryRepository>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(false);
        _validator = new CreateCategoryValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق لقسم رئيسي (Parent = null) أو قسم فرعي صالح
    [Theory]
    [InlineData("المشروبات", null)]
    [InlineData("عصائر طبيعية", 5)]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid(string name, int? parentId)
    {
        (await _validator.ValidateAsync(new CreateCategoryCommand(name, parentId))).IsValid.Should().BeTrue();
    }

    // يفحص رفض القسم عند اسم قصير أو مسافات مزدوجة أو ParentCategoryId <= 0 أو اسم مكرر في نفس المستوى
    [Fact]
    public async Task ValidateAsync_WhenFieldsOrDuplicateNameInSameLevelAreInvalid_ShouldFail()
    {
        (await _validator.ValidateAsync(new CreateCategoryCommand("أب", null))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateCategoryCommand("قسم  فرعي", null))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateCategoryCommand("المشروبات", 0))).IsValid.Should().BeFalse();

        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(new CreateCategoryCommand("المشروبات", 5))).IsValid.Should().BeFalse();
    }
}