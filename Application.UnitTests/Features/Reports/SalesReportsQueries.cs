using Application.DTOs.Reports.SalesReports;
using Application.Features.Reports.Queries.SalesQueries.GetProfitAndLoss;
using Application.Features.Reports.Queries.SalesQueries.GetSalesByCategory;
using Application.Features.Reports.Queries.SalesQueries.GetSalesByProduct;
using Application.Features.Reports.Queries.SalesQueries.GetSalesSummary;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Reports;

public class SalesReportsQueries
{
    private readonly Mock<IReportsRepository> _repoMock = new();

    #region 1. اختبارات Validators (التحقق من النطاق الزمني والخيارات)

    // يفحص رفض تقرير ملخص المبيعات إذا كان تاريخ النهاية أقدم من تاريخ البداية
    [Fact]
    public void SalesSummaryValidator_WhenToDateBeforeFromDate_ShouldFail()
    {
        var validator = new GetSalesSummaryQueryValidator();
        var query = new GetSalesSummaryQuery(new DateTime(2026, 4, 10), new DateTime(2026, 4, 1));

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetSalesSummaryQuery.ToDate));
    }

    // يفحص رفض تقرير ملخص المبيعات عند تجاوز النطاق الزمني سنتين (731 يوماً) أو تمرير GroupBy غير صالح
    [Fact]
    public void SalesSummaryValidator_WhenRangeExceedsTwoYearsOrInvalidGroupBy_ShouldFail()
    {
        var validator = new GetSalesSummaryQueryValidator();
        var query = new GetSalesSummaryQuery(
            new DateTime(2023, 1, 1),
            new DateTime(2026, 1, 1),
            GroupBy: "Weekly");

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetSalesSummaryQuery.GroupBy));
    }

    // يفحص قبول تقرير ملخص المبيعات بمدخلات صالحة (Day أو Month)
    [Theory]
    [InlineData("Day")]
    [InlineData("Month")]
    public void SalesSummaryValidator_WhenValid_ShouldPass(string groupBy)
    {
        var validator = new GetSalesSummaryQueryValidator();
        var query = new GetSalesSummaryQuery(new DateTime(2026, 4, 1), new DateTime(2026, 4, 30), groupBy, LocationId: 1, CashierUserId: 2);

        validator.Validate(query).IsValid.Should().BeTrue();
    }

    // يفحص رفض تقرير المبيعات حسب الصنف عند تمرير SortBy غير صالح أو PageSize خارج النطاق (1..100)
    [Fact]
    public void SalesByProductValidator_WhenInvalidSortOrPaging_ShouldFail()
    {
        var validator = new GetSalesByProductQueryValidator();
        var query = new GetSalesByProductQuery(
            new DateTime(2026, 4, 1),
            new DateTime(2026, 4, 30),
            SortBy: "Unknown",
            PageNumber: 0,
            PageSize: 500);

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetSalesByProductQuery.SortBy));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetSalesByProductQuery.PageNumber));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetSalesByProductQuery.PageSize));
    }

    // يفحص رفض تقرير المبيعات حسب القسم عند تمرير SortBy غير صالح
    [Fact]
    public void SalesByCategoryValidator_WhenInvalidSortBy_ShouldFail()
    {
        var validator = new GetSalesByCategoryQueryValidator();
        var query = new GetSalesByCategoryQuery(new DateTime(2026, 4, 1), new DateTime(2026, 4, 30), SortBy: "BadSort");

        validator.Validate(query).IsValid.Should().BeFalse();
    }

    // يفحص رفض قائمة الدخل عند تمرير LocationId <= 0 أو تاريخ نهاية قبل البداية
    [Fact]
    public void ProfitAndLossValidator_WhenInvalidLocationOrDates_ShouldFail()
    {
        var validator = new GetProfitAndLossQueryValidator();
        var query = new GetProfitAndLossQuery(new DateTime(2026, 4, 10), new DateTime(2026, 4, 5), LocationId: 0);

        var result = validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetProfitAndLossQuery.LocationId));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetProfitAndLossQuery.ToDate));
    }

    #endregion

    #region 2. اختبارات Handlers (استدعاء IReportsRepository وإرجاع النتيجة بنجاح)

    // يفحص تمرير معاملات GetSalesSummaryQuery بدقة إلى IReportsRepository وإرجاع Result.Success
    [Fact]
    public async Task GetSalesSummaryHandler_ShouldCallRepositoryAndReturnSuccess()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        var expected = new SalesSummaryReportDto(
            from, to, "Day", 1, 2, 10, 1,
            10_000m, 0m, 500m, 10_500m, 1_000m, 50m, 1_050m,
            9_000m, 450m, 9_450m, 6_000m, 600m, 5_400m, 0m,
            3_600m, 40m, 1_050m,
            new SalesPaymentBreakdownDto(9_450m, 0m, 0m, 0m),
            Array.Empty<SalesSummaryBucketDto>());

        _repoMock.Setup(r => r.GetSalesSummaryAsync(from, to, "Day", 1, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var handler = new GetSalesSummaryQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetSalesSummaryQuery(from, to, "Day", 1, 2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(expected);
    }

    // يفحص تمرير معاملات GetSalesByProductQuery بدقة إلى IReportsRepository وإرجاع Result.Success
    [Fact]
    public async Task GetSalesByProductHandler_ShouldCallRepositoryAndReturnSuccess()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        var expected = new SalesByProductReportDto(
            from, to, 1, 5, "Profit", 0, 0m, 0m, 0m, 0m,
            new PagedResult<ProductSalesPerformanceDto>());

        _repoMock.Setup(r => r.GetSalesByProductAsync(from, to, 1, 5, "حليب", "Profit", 2, 15, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var handler = new GetSalesByProductQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetSalesByProductQuery(from, to, 1, 5, "حليب", "Profit", 2, 15), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(expected);
    }

    // يفحص تمرير معاملات GetSalesByCategoryQuery بدقة إلى IReportsRepository وإرجاع Result.Success
    [Fact]
    public async Task GetSalesByCategoryHandler_ShouldCallRepositoryAndReturnSuccess()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        var expected = new SalesByCategoryReportDto(from, to, null, "Revenue", 0m, 0m, 0m, 0m, Array.Empty<CategorySalesPerformanceDto>());

        _repoMock.Setup(r => r.GetSalesByCategoryAsync(from, to, null, "Revenue", It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var handler = new GetSalesByCategoryQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetSalesByCategoryQuery(from, to), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(expected);
    }

    // يفحص تمرير معاملات GetProfitAndLossQuery بدقة إلى IReportsRepository وإرجاع Result.Success
    [Fact]
    public async Task GetProfitAndLossHandler_ShouldCallRepositoryAndReturnSuccess()
    {
        var from = new DateTime(2026, 4, 1);
        var to = new DateTime(2026, 4, 30);
        var expected = new ProfitAndLossReportDto(
            from, to, 1, 10_000m, 1_000m, 9_000m, 450m,
            6_000m, 600m, 5_400m, 3_600m, 40m,
            1_000m, Array.Empty<ExpenseBreakdownItemDto>(),
            200m, 100m, 0m, -50m, 2_250m, 25m);

        _repoMock.Setup(r => r.GetProfitAndLossAsync(from, to, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var handler = new GetProfitAndLossQueryHandler(_repoMock.Object);
        var result = await handler.Handle(new GetProfitAndLossQuery(from, to, 1), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeSameAs(expected);
    }

    #endregion
}