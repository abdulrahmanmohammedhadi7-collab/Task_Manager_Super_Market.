using System.Linq.Expressions;
using Application.Features.OpeningBalances.Commands.CreateOpeningBalance;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.OpeningBalances.Commands.CreateOpeningBalance;

public class CreateOpeningBalanceCommandHandlerTests
{
    private readonly Mock<IOpeningBalanceRepository> _obRepoMock;
    private readonly Mock<ISupplierRepository> _supplierRepoMock;
    private readonly Mock<ICustomerRepository> _customerRepoMock;
    private readonly Mock<IGenericRepository<Currency>> _currencyRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly CreateOpeningBalanceCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 11, 0, 0);

    public CreateOpeningBalanceCommandHandlerTests()
    {
        _obRepoMock = new Mock<IOpeningBalanceRepository>();
        _supplierRepoMock = new Mock<ISupplierRepository>();
        _customerRepoMock = new Mock<ICustomerRepository>();
        _currencyRepoMock = new Mock<IGenericRepository<Currency>>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(true);
        _customerRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Customer, bool>>>())).ReturnsAsync(true);
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(true);

        _sut = new CreateOpeningBalanceCommandHandler(
            _obRepoMock.Object, _supplierRepoMock.Object, _customerRepoMock.Object,
            _currencyRepoMock.Object, _userMock.Object, _dateTimeMock.Object);
    }

    // يفحص رفض الإنشاء برمز 400 إذا كان المورد أو العميل أو العملة غير موجود أو معطلاً
    [Fact]
    public async Task Handle_WhenSupplierCustomerOrCurrencyInactive_ShouldReturn400WithoutSaving()
    {
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new CreateOpeningBalanceCommand(20, null, 1, 1_000m), CancellationToken.None)).StatusCode.Should().Be(400);
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(true);

        _customerRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Customer, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new CreateOpeningBalanceCommand(null, 10, 1, 1_000m), CancellationToken.None)).StatusCode.Should().Be(400);
        _customerRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Customer, bool>>>())).ReturnsAsync(true);

        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new CreateOpeningBalanceCommand(null, 10, 1, 1_000m), CancellationToken.None)).StatusCode.Should().Be(400);

        _obRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح إنشاء رصيد افتتاحي برمز 201 وتعبئة حقول التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenValidRequest_ShouldCreateOpeningBalanceAndReturn201()
    {
        OpeningBalance? saved = null;
        _obRepoMock
            .Setup(r => r.AddAsync(It.IsAny<OpeningBalance>()))
            .Callback<OpeningBalance>(ob => { ob.BalanceId = 55; saved = ob; })
            .ReturnsAsync((OpeningBalance ob) => ob);

        var result = await _sut.Handle(new CreateOpeningBalanceCommand(20, null, 3, 2_500m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(55);
        saved!.SupplierId.Should().Be(20);
        saved.CustomerId.Should().BeNull();
        saved.CurrencyId.Should().Be(3);
        saved.Amount.Should().Be(2_500m);
        saved.CreatedBy.Should().Be(7);
        saved.CreatedAt.Should().Be(_fixedNow);
        _obRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}