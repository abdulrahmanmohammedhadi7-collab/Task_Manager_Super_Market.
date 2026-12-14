using Application.Features.Customers.Commands.DeactivateCustomers;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Customers.Commands.DeactivateCustomers;

public class DeactivateCustomerCommandHandlerTests
{
    private readonly Mock<ICustomerRepository> _repoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly DeactivateCustomerCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 16, 0, 0);

    public DeactivateCustomerCommandHandlerTests()
    {
        _repoMock = new Mock<ICustomerRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _repoMock.Setup(r => r.HasAnyOutstandingBalanceAsync(It.IsAny<int>())).ReturnsAsync(false);

        _sut = new DeactivateCustomerCommandHandler(_repoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص الفشل دون حفظ إذا لم يوجد العميل المطلوب تعطيله
    [Fact]
    public async Task Handle_WhenCustomerNotFound_ShouldReturnFailureWithoutSaving()
    {
        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync((Customer?)null);

        var result = await _sut.Handle(new DeactivateCustomerCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        _repoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص إرجاع SuccessWithNote (WasAlreadyInRequestedState = true) دون حفظ إذا كان العميل معطلاً مسبقاً
    [Fact]
    public async Task Handle_WhenCustomerAlreadyInactive_ShouldReturnSuccessWithNoteWithoutSaving()
    {
        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Customer { CustomerId = 10, IsActive = false });

        var result = await _sut.Handle(new DeactivateCustomerCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _repoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص منع تعطيل العميل إذا كان رصيده المالي غير مصفر (له ديون أو مستحقات)
    [Fact]
    public async Task Handle_WhenCustomerHasOutstandingBalance_ShouldReturnFailureWithoutSaving()
    {
        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Customer { CustomerId = 10, IsActive = true });
        _repoMock.Setup(r => r.HasAnyOutstandingBalanceAsync(10)).ReturnsAsync(true);

        var result = await _sut.Handle(new DeactivateCustomerCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("غير مصفر");
        _repoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعطيل عميل نشط رصيده صفراً وتحديث جميع حقول التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenValidActiveCustomerWithZeroBalance_ShouldDeactivateAndSave()
    {
        var customer = new Customer { CustomerId = 10, IsActive = true };
        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(customer);

        var result = await _sut.Handle(new DeactivateCustomerCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        customer.IsActive.Should().BeFalse();
        customer.DeactivatedByUserId.Should().Be(7);
        customer.DeactivatedDate.Should().Be(_fixedNow);
        customer.LastModified.Should().Be(_fixedNow);
        customer.UserModified.Should().Be(7);
        _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}