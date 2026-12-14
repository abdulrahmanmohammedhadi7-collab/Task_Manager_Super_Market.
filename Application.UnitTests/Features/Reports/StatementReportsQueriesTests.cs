using Application.DTOs.Reports.StatementsReport;
using Application.Features.Reports.Queries.StatmentQueries.GetAccountStatement;
using Application.Features.Reports.Queries.StatmentQueries.GetCustomerStatement;
using Application.Features.Reports.Queries.StatmentQueries.GetSupplierStatement;
using Application.Interfaces.Persistence;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Reports;

public class StatementReportsQueriesTests
{
    private readonly Mock<IReportsRepository> _repoMock = new();

    #region 1. اختبارات Validators (كشوف الحسابات الثلاثة)

    // يفحص رفض كشف حساب العميل عند CustomerId <= 0 أو تاريخ نهاية قبل البداية أو نطاق أكبر من سنتين
    [Fact]
    public void CustomerStatementValidator_WhenInvalidInputs_ShouldFail()
    {
        var validator = new GetCustomerStatementQueryValidator();

        var r1 = validator.Validate(new GetCustomerStatementQuery(0, new DateTime(2026, 4, 10), new DateTime(2026, 4, 1)));
        r1.IsValid.Should().BeFalse();
        r1.Errors.Should().Contain(e => e.PropertyName == nameof(GetCustomerStatementQuery.CustomerId));
        r1.Errors.Should().Contain(e => e.PropertyName == nameof(GetCustomerStatementQuery.ToDate));

        var r2 = validator.Validate(new GetCustomerStatementQuery(1, new DateTime(2023, 1, 1), new DateTime(2026, 1, 1)));
        r2.IsValid.Should().BeFalse();
    }

    // يفحص قبول كشف حساب العميل بمدخلات صالحة
    [Fact]
    public void CustomerStatementValidator_WhenValid_ShouldPass()
    {
        var validator = new GetCustomerStatementQueryValidator();
        var query = new GetCustomerStatementQuery(5, new DateTime(2026, 4, 1), new DateTime(2026, 4, 30));

        validator.Validate(query).IsValid.Should().BeTrue();
    }

    // يفحص رفض كشف حساب المورد عند SupplierId <= 0 أو CurrencyId <= 0 أو تاريخ نهاية قبل البداية
    [Fact]
    public void SupplierStatementValidator_WhenInvalidInputs_ShouldFail()
    {
        var validator = new GetSupplierStatementQueryValidator();
        var query = new GetSupplierStatementQuery(0, new DateTime(2026, 5, 10), new DateTime(2026, 5, 1), CurrencyId: 0);

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetSupplierStatementQuery.SupplierId));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetSupplierStatementQuery.CurrencyId));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetSupplierStatementQuery.ToDate));
    }

    // يفحص قبول كشف حساب المورد سواء مع CurrencyId محدد أو null (العملة الافتراضية)
    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(3)]
    public void SupplierStatementValidator_WhenValid_ShouldPass(int? currencyId)
    {
        var validator = new GetSupplierStatementQueryValidator();
        var query = new GetSupplierStatementQuery(2, new DateTime(2026, 4, 1), new DateTime(2026, 4, 30), currencyId);

        validator.Validate(query).IsValid.Should().BeTrue();
    }

    // يفحص رفض كشف الحساب المالي عند AccountId <= 0 أو نطاق تاريخ غير صالح
    [Fact]
    public void AccountStatementValidator_WhenInvalidInputs_ShouldFail()
    {
        var validator = new GetAccountStatementQueryValidator();
        var query = new GetAccountStatementQuery(-1, new DateTime(2026, 4, 20), new DateTime(2026, 4, 10));

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetAccountStatementQuery.AccountId));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetAccountStatementQuery.ToDate));
    }

    // يفحص قبول كشف الحساب المالي بمدخلات صالحة
    [Fact]
    public void AccountStatementValidator_WhenValid_ShouldPass()
    {
        var validator = new GetAccountStatementQueryValidator();
        var query = new GetAccountStatementQuery(3, new DateTime(2026, 4, 1), new DateTime(2026, 4, 30));

        validator.Validate(query).IsValid.Should().BeTrue();
    }

    #endregion

    #region 2. اختبارات Handlers (المسار السعيد 200 وحالة عدم الوجود 404)

    // يفحص إرجاع 404 من GetCustomerStatementQueryHandler إذا لم يُوجد العميل
    [Fact]
    public async Task CustomerStatementHandler_WhenCustomerNotFound_ShouldReturn404()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        _repoMock.Setup(r => r.GetCustomerStatementAsync(999, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync((CustomerStatementReportDto?)null);

        var handler = new GetCustomerStatementQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetCustomerStatementQuery(999, from, to), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 200 وكشف الحساب الكامل من GetCustomerStatementQueryHandler عند وجود العميل
    [Fact]
    public async Task CustomerStatementHandler_WhenCustomerExists_ShouldReturnSuccess()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        var dto = new CustomerStatementReportDto(
            5, "عميل اختبار", "777000000", 50_000m, from, to,
            1_000m, 5_000m, 2_000m, 4_000m, Array.Empty<CustomerStatementLineDto>());

        _repoMock.Setup(r => r.GetCustomerStatementAsync(5, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var handler = new GetCustomerStatementQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetCustomerStatementQuery(5, from, to), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(dto);
    }

    // يفحص إرجاع 404 من GetSupplierStatementQueryHandler إذا لم يُوجد المورد أو العملة
    [Fact]
    public async Task SupplierStatementHandler_WhenSupplierOrCurrencyNotFound_ShouldReturn404()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        _repoMock.Setup(r => r.GetSupplierStatementAsync(888, 2, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync((SupplierStatementReportDto?)null);

        var handler = new GetSupplierStatementQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetSupplierStatementQuery(888, from, to, 2), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 200 وكشف حساب المورد من GetSupplierStatementQueryHandler بالعملة المطلوبة
    [Fact]
    public async Task SupplierStatementHandler_WhenSupplierExists_ShouldReturnSuccess()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        var dto = new SupplierStatementReportDto(
            7, "مورد اختبار", "771111111", 3, "SAR", from, to,
            500m, 1_500m, 400m, 1_600m, Array.Empty<SupplierStatementLineDto>());

        _repoMock.Setup(r => r.GetSupplierStatementAsync(7, 3, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var handler = new GetSupplierStatementQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetSupplierStatementQuery(7, from, to, 3), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(dto);
    }

    // يفحص إرجاع 404 من GetAccountStatementQueryHandler إذا لم يُوجد الحساب المالي
    [Fact]
    public async Task AccountStatementHandler_WhenAccountNotFound_ShouldReturn404()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        _repoMock.Setup(r => r.GetAccountStatementAsync(777, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AccountStatementReportDto?)null);

        var handler = new GetAccountStatementQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetAccountStatementQuery(777, from, to), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 200 وكشف الحساب المالي من GetAccountStatementQueryHandler عند وجود الحساب
    [Fact]
    public async Task AccountStatementHandler_WhenAccountExists_ShouldReturnSuccess()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        var dto = new AccountStatementReportDto(
              3, "الخزينة الرئيسية", 1, "YER", from, to,
              20_000m, 10_000m, 5_000m, 5_000m, 25_000m,
              20_000m, 10_000m, 5_000m, 5_000m, 25_000m,
              Array.Empty<AccountStatementLineDto>());

        _repoMock.Setup(r => r.GetAccountStatementAsync(3, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var handler = new GetAccountStatementQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetAccountStatementQuery(3, from, to), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(dto);
    }

    #endregion
}