using Application.DTOs.Reports.OperationalReports;
using Application.Features.Reports.Queries.OperationalQueries.GetAuditVoidsAndReturns;
using Application.Features.Reports.Queries.OperationalQueries.GetCashierVariance;
using Application.Features.Reports.Queries.OperationalQueries.GetExpiryAlerts;
using Application.Features.Reports.Queries.OperationalQueries.GetLowStockAlerts;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Reports;

public class OperationalReportsQueriesTests
{
    private readonly Mock<IReportsRepository> _repoMock = new();

    #region 1. اختبارات Validators (التقارير التشغيلية الأربعة)

    // يفحص رفض تقرير فروقات الكاشيرات عند تاريخ نهاية أقدم من البداية أو LocationId/CashierUserId <= 0
    [Fact]
    public void CashierVarianceValidator_WhenInvalidInputs_ShouldFail()
    {
        var validator = new GetCashierVarianceQueryValidator();
        var query = new GetCashierVarianceQuery(
            new DateTime(2026, 5, 10), new DateTime(2026, 5, 1), LocationId: 0, CashierUserId: -2);

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetCashierVarianceQuery.ToDate));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetCashierVarianceQuery.LocationId));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetCashierVarianceQuery.CashierUserId));
    }

    // يفحص قبول تقرير فروقات الكاشيرات بمدخلات صالحة
    [Fact]
    public void CashierVarianceValidator_WhenValid_ShouldPass()
    {
        var validator = new GetCashierVarianceQueryValidator();
        var query = new GetCashierVarianceQuery(
            new DateTime(2026, 4, 1), new DateTime(2026, 4, 30), LocationId: 1, CashierUserId: 3, OnlyWithVariance: true);

        validator.Validate(query).IsValid.Should().BeTrue();
    }

    // يفحص رفض تقرير الرقابة والإلغاءات عند تمرير تصنيف Category غير مدعوم أو تواريخ معكوسة
    [Fact]
    public void AuditVoidsValidator_WhenInvalidCategoryOrDates_ShouldFail()
    {
        var validator = new GetAuditVoidsAndReturnsQueryValidator();
        var query = new GetAuditVoidsAndReturnsQuery(
            new DateTime(2026, 4, 15), new DateTime(2026, 4, 1), Category: "InvalidCategory");

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetAuditVoidsAndReturnsQuery.ToDate));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetAuditVoidsAndReturnsQuery.Category));
    }

    // يفحص قبول جميع تصنيفات الرقابة المعتمدة في GetAuditVoidsAndReturnsQueryValidator
    [Theory]
    [InlineData("All")]
    [InlineData("CancelledOrders")]
    [InlineData("OrderReturns")]
    [InlineData("CancelledCash")]
    [InlineData("CancelledBatches")]
    [InlineData("CancelledPurchases")]
    public void AuditVoidsValidator_WhenValidCategory_ShouldPass(string category)
    {
        var validator = new GetAuditVoidsAndReturnsQueryValidator();
        var query = new GetAuditVoidsAndReturnsQuery(new DateTime(2026, 4, 1), new DateTime(2026, 4, 30), Category: category);

        validator.Validate(query).IsValid.Should().BeTrue();
    }

    // يفحص رفض تقرير قريبة انتهاء الصلاحية عند DaysAhead خارج (0..730) أو PageSize خارج (1..100) أو LocationId <= 0
    [Fact]
    public void ExpiryAlertsValidator_WhenInvalidInputs_ShouldFail()
    {
        var validator = new GetExpiryAlertsQueryValidator();
        var query = new GetExpiryAlertsQuery(DaysAhead: 999, LocationId: 0, PageNumber: 0, PageSize: 200);

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetExpiryAlertsQuery.DaysAhead));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetExpiryAlertsQuery.LocationId));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetExpiryAlertsQuery.PageNumber));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetExpiryAlertsQuery.PageSize));
    }

    // يفحص قبول تقرير قريبة انتهاء الصلاحية بمدخلات صالحة
    [Fact]
    public void ExpiryAlertsValidator_WhenValid_ShouldPass()
    {
        var validator = new GetExpiryAlertsQueryValidator();
        validator.Validate(new GetExpiryAlertsQuery(DaysAhead: 30, LocationId: 1, OnlyInStock: true, PageNumber: 1, PageSize: 20))
            .IsValid.Should().BeTrue();
    }

    // يفحص رفض تقرير النواقص عند LocationId <= 0 أو CategoryId <= 0 أو ترقيم صفحات غير صالح
    [Fact]
    public void LowStockAlertsValidator_WhenInvalidInputs_ShouldFail()
    {
        var validator = new GetLowStockAlertsQueryValidator();
        var query = new GetLowStockAlertsQuery(LocationId: -1, CategoryId: 0, PageNumber: 0, PageSize: 150);

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetLowStockAlertsQuery.LocationId));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetLowStockAlertsQuery.CategoryId));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetLowStockAlertsQuery.PageNumber));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetLowStockAlertsQuery.PageSize));
    }

    // يفحص قبول تقرير النواقص بمدخلات صالحة
    [Fact]
    public void LowStockAlertsValidator_WhenValid_ShouldPass()
    {
        var validator = new GetLowStockAlertsQueryValidator();
        validator.Validate(new GetLowStockAlertsQuery(LocationId: 2, CategoryId: 4, OnlyOutOfStock: false, PageNumber: 1, PageSize: 50))
            .IsValid.Should().BeTrue();
    }

    #endregion

    #region 2. اختبارات Handlers (استدعاء IReportsRepository وتمرير كل المعاملات بدقة)

    // يفحص تمرير معاملات GetCashierVarianceQuery إلى IReportsRepository وإرجاع النتيجة بنجاح
    [Fact]
    public async Task CashierVarianceHandler_ShouldCallRepositoryAndReturnSuccess()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        var expected = new CashierVarianceReportDto(
            from, to, 1, 2, 3, 1, 1, 1, 500m, 200m, -300m,
            Array.Empty<CashierVarianceSummaryItemDto>(), Array.Empty<ClosedPeriodVarianceDetailDto>());

        _repoMock.Setup(r => r.GetCashierVarianceAsync(from, to, 1, 2, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var handler = new GetCashierVarianceQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetCashierVarianceQuery(from, to, 1, 2, true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(expected);
    }

    // يفحص تمرير معاملات GetAuditVoidsAndReturnsQuery إلى IReportsRepository وإرجاع النتيجة بنجاح
    [Fact]
    public async Task AuditVoidsHandler_ShouldCallRepositoryAndReturnSuccess()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        var expected = new AuditVoidsAndReturnsReportDto(
            from, to, 1, 5, "CancelledOrders",
            2, 15_000m, 0, 0m, 0, 0m, 0, 0, 0m,
            Array.Empty<UserAuditActivitySummaryDto>(), Array.Empty<AuditEventItemDto>());

        _repoMock.Setup(r => r.GetAuditVoidsAndReturnsAsync(from, to, 1, 5, "CancelledOrders", It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var handler = new GetAuditVoidsAndReturnsQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetAuditVoidsAndReturnsQuery(from, to, 1, 5, "CancelledOrders"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(expected);
    }

    // يفحص تمرير معاملات GetExpiryAlertsQuery إلى IReportsRepository وإرجاع النتيجة بنجاح
    [Fact]
    public async Task ExpiryAlertsHandler_ShouldCallRepositoryAndReturnSuccess()
    {
        var expected = new ExpiryAlertsReportDto(
            new DateOnly(2026, 4, 15), 30, 1, true, 1, 2, 3, 25_000m,
            new PagedResult<ExpiryAlertItemDto>());

        _repoMock.Setup(r => r.GetExpiryAlertsAsync(30, 1, true, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var handler = new GetExpiryAlertsQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetExpiryAlertsQuery(30, 1, true, 1, 20), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(expected);
    }

    // يفحص تمرير معاملات GetLowStockAlertsQuery إلى IReportsRepository وإرجاع النتيجة بنجاح
    [Fact]
    public async Task LowStockAlertsHandler_ShouldCallRepositoryAndReturnSuccess()
    {
        var expected = new LowStockAlertsReportDto(
            1, 4, true, 5, 2, new PagedResult<LowStockAlertItemDto>());

        _repoMock.Setup(r => r.GetLowStockAlertsAsync(1, 4, true, 2, 15, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var handler = new GetLowStockAlertsQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetLowStockAlertsQuery(1, 4, true, 2, 15), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(expected);
    }

    #endregion
}