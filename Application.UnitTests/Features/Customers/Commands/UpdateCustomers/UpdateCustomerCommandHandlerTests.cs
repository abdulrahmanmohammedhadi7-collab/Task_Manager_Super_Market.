using Application.Features.Customers.Commands.UpdateCustomers;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Customers.Commands.UpdateCustomers;

public class UpdateCustomerCommandHandlerTests
{
    private readonly Mock<ICustomerRepository> _repoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly UpdateCustomerCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 27, 15, 30, 0);

    public UpdateCustomerCommandHandlerTests()
    {
        _repoMock = new Mock<ICustomerRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);

        _sut = new UpdateCustomerCommandHandler(_repoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص إرجاع 404 إذا لم يوجد العميل، وفشل 400 إذا كان العميل معطّلاً دون حفظ (اختبار للإصلاح #2)
    [Fact]
    public async Task Handle_WhenCustomerNotFoundOrInactive_ShouldReturnFailureWithoutSaving()
    {
        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync((Customer?)null);
        (await _sut.Handle(new UpdateCustomerCommand(10, "سالم", "777123456", 0m), CancellationToken.None)).StatusCode.Should().Be(404);

        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Customer { CustomerId = 10, IsActive = false });
        var inactiveRes = await _sut.Handle(new UpdateCustomerCommand(10, "سالم", "777123456", 0m), CancellationToken.None);
        inactiveRes.IsSuccess.Should().BeFalse();
        inactiveRes.StatusCode.Should().Be(400);

        _repoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح تعديل بيانات عميل نشط وقص المسافات وتحديث الحد الائتماني وبيانات التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenActiveCustomer_ShouldUpdateTrimmedFieldsAndSave()
    {
        var customer = new Customer { CustomerId = 10, Name = "قديم", Phone = "777000000", CreditLimit = 10_000m, IsActive = true };
        _repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(customer);

        var result = await _sut.Handle(new UpdateCustomerCommand(10, "  سالم الجديد  ", "  777123456  ", 75_000m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        customer.Name.Should().Be("سالم الجديد");
        customer.Phone.Should().Be("777123456");
        customer.CreditLimit.Should().Be(75_000m);
        customer.LastModified.Should().Be(_fixedNow);
        customer.UserModified.Should().Be(7);

        _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}