using System.Linq.Expressions;
using Application.Features.Locations.Commands.CreateLocation;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Locations.Commands.CreateLocation;

public class CreateLocationValidatorTests
{
    private readonly Mock<IGenericRepository<Location>> _repoMock;
    private readonly CreateLocationValidator _validator;

    public CreateLocationValidatorTests()
    {
        _repoMock = new Mock<IGenericRepository<Location>>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(false);
        _validator = new CreateLocationValidator(_repoMock.Object);
    }

    // يفحص قبول إنشاء فرع بيع أو مخزن صالح (حتى مع كتابة النوع بحروف صغيرة مثل branch)
    [Theory]
    [InlineData("فرع الستين", LocationTypes.Branch)]
    [InlineData("المخزن المركزي", "warehouse")]
    public async Task ValidateAsync_WhenValid_ShouldBeValid(string name, string type)
    {
        (await _validator.ValidateAsync(new CreateLocationCommand(name, type))).IsValid.Should().BeTrue();
    }

    // يفحص رفض الموقع عند نوع غير صالح، اسم قصير/مكرر/بمسافات مزدوجة
    [Fact]
    public async Task ValidateAsync_WhenInvalidOrDuplicateName_ShouldFail()
    {
        (await _validator.ValidateAsync(new CreateLocationCommand("فرع الستين", "SHOP"))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateLocationCommand("أب", LocationTypes.Branch))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateLocationCommand("فرع  الستين", LocationTypes.Branch))).IsValid.Should().BeFalse();

        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(new CreateLocationCommand("فرع الستين", LocationTypes.Branch))).IsValid.Should().BeFalse();
    }
}

public class CreateLocationCommandHandlerTests
{
    // يفحص إنشاء الموقع بقص مسافات الاسم وتوحيد LocationType إلى أحرف كبيرة وتعبئة حقول التدقيق
    [Fact]
    public async Task Handle_WhenValidRequest_ShouldTrimNameUppercaseTypeSaveAndReturn201()
    {
        var repoMock = new Mock<IGenericRepository<Location>>();
        var userMock = new Mock<ICurrentUserService>();
        var dateTimeMock = new Mock<IDateTimeProvider>();
        var fixedNow = new DateTime(2026, 3, 30, 9, 0, 0);

        userMock.Setup(u => u.UserId).Returns(7);
        dateTimeMock.Setup(d => d.Now).Returns(fixedNow);

        Location? saved = null;
        repoMock.Setup(r => r.AddAsync(It.IsAny<Location>()))
            .Callback<Location>(l => { l.LocationId = 5; saved = l; })
            .ReturnsAsync((Location l) => l);

        var sut = new CreateLocationCommandHandler(repoMock.Object, userMock.Object, dateTimeMock.Object);
        var result = await sut.Handle(new CreateLocationCommand("  فرع حدة  ", "branch"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(5);
        saved!.LocationName.Should().Be("فرع حدة");
        saved.LocationType.Should().Be(LocationTypes.Branch);
        saved.IsActive.Should().BeTrue();
        saved.CreatedAt.Should().Be(fixedNow);
        repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}