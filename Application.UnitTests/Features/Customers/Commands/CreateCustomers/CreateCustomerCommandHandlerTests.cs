using Application.Features.Customers.Commands.CreateCustomers;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Customers.Commands.CreateCustomers;

public class CreateCustomerCommandHandlerTests
{
    private readonly Mock<ICustomerRepository> _repoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly CreateCustomerCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 15, 0, 0);

    public CreateCustomerCommandHandlerTests()
    {
        _repoMock = new Mock<ICustomerRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);

        _sut = new CreateCustomerCommandHandler(_repoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص إنشاء عميل جديد بنجاح وقص مسافات الاسم والهاتف وتعيين العملة الافتراضية 1 وبيانات التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenValidRequest_ShouldCreateCustomerTrimmedAndSave()
    {
        Customer? saved = null;
        _repoMock
            .Setup(r => r.AddAsync(It.IsAny<Customer>()))
            .Callback<Customer>(c => { c.CustomerId = 25; saved = c; })
            .ReturnsAsync((Customer c) => c);

        var result = await _sut.Handle(new CreateCustomerCommand("  سالم علي  ", "  777123456  ", 50_000m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be(25);

        saved!.Name.Should().Be("سالم علي");
        saved.Phone.Should().Be("777123456");
        saved.DefaultCurrencyId.Should().Be(1);
        saved.CreditLimit.Should().Be(50_000m);
        saved.IsActive.Should().BeTrue();
        saved.CreatedAt.Should().Be(_fixedNow);
        saved.CreatedBy.Should().Be(7);

        _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}