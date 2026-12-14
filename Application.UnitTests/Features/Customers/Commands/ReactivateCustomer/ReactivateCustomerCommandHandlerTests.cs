using Application.Features.Customers.Commands.ReactivateCustomers;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Customers.Commands.ReactivateCustomers;

public class ReactivateCustomerCommandHandlerTests
{
    private readonly Mock<ICustomerRepository> _repoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly ReactivateCustomerCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 16, 30, 0);

    public ReactivateCustomerCommandHandlerTests()
    {
        _repoMock = new Mock<ICustomerRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);

        _sut = new ReactivateCustomerCommandHandler(_repoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص إرجاع 404 إذا لم يوجد العميل، وSuccessWithNote إذا كان مفعلاً مسبقاً دون حفظ
    [Fact]
    public async Task Handle_WhenCustomerNotFoundOrAlreadyActive_ShouldReturn404OrSuccessWithNote()
    {
        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync((Customer?)null);
        (await _sut.Handle(new ReactivateCustomerCommand(10), CancellationToken.None)).StatusCode.Should().Be(404);

        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Customer { CustomerId = 10, IsActive = true });
        var already = await _sut.Handle(new ReactivateCustomerCommand(10), CancellationToken.None);
        already.IsSuccess.Should().BeTrue();
        already.WasAlreadyInRequestedState.Should().BeTrue();
        _repoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح إعادة تفعيل عميل معطّل وتصفير بيانات التعطيل وتحديث بيانات التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenInactiveCustomer_ShouldReactivateResetDeactivationFieldsAndSave()
    {
        var customer = new Customer
        {
            CustomerId = 10,
            IsActive = false,
            DeactivatedByUserId = 2,
            DeactivatedDate = _fixedNow.AddDays(-3)
        };
        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(customer);

        var result = await _sut.Handle(new ReactivateCustomerCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        customer.IsActive.Should().BeTrue();
        customer.DeactivatedByUserId.Should().BeNull();
        customer.DeactivatedDate.Should().BeNull();
        customer.LastModified.Should().Be(_fixedNow);
        customer.UserModified.Should().Be(7);
        _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}