using Application.Features.Reports.Queries.OperationalQueries.GetAuditVoidsAndReturns;
using Application.Features.Reports.Queries.OperationalQueries.GetCashierVariance;
using Application.Features.Reports.Queries.OperationalQueries.GetExpiryAlerts;
using Application.Features.Reports.Queries.OperationalQueries.GetLowStockAlerts;
using Application.Features.Reports.Queries.SalesQueries.GetProfitAndLoss;
using Application.Features.Reports.Queries.SalesQueries.GetSalesByCategory;
using Application.Features.Reports.Queries.SalesQueries.GetSalesByProduct;
using Application.Features.Reports.Queries.SalesQueries.GetSalesSummary;
using Application.Features.Reports.Queries.StatmentQueries.GetAccountStatement;
using Application.Features.Reports.Queries.StatmentQueries.GetCustomerStatement;
using Application.Features.Reports.Queries.StatmentQueries.GetSupplierStatement;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[Route("api/[controller]")]
public class ReportsController : BaseApiController
{
    private readonly IMediator _mediator;
    public ReportsController(IMediator mediator) => _mediator = mediator;

    [HttpGet("sales-summary")]
    [Authorize(Policy = "VIEW_SALES_SUMMARY_REPORT")]
    public async Task<IActionResult> GetSalesSummary(
        [FromQuery] GetSalesSummaryQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("sales-by-product")]
    [Authorize(Policy = "VIEW_SALES_BY_PRODUCT_REPORT")]
    public async Task<IActionResult> GetSalesByProduct(
        [FromQuery] GetSalesByProductQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("sales-by-category")]
    [Authorize(Policy = "VIEW_SALES_BY_PRODUCT_REPORT")]
    public async Task<IActionResult> GetSalesByCategory(
        [FromQuery] GetSalesByCategoryQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("profit-and-loss")]
    [Authorize(Policy = "VIEW_PROFIT_AND_LOSS_REPORT")]
    public async Task<IActionResult> GetProfitAndLoss(
        [FromQuery] GetProfitAndLossQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("customer-statement")]
    [Authorize(Policy = "VIEW_CUSTOMER_STATEMENT_REPORT")]
    public async Task<IActionResult> GetCustomerStatement(
        [FromQuery] GetCustomerStatementQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("supplier-statement")]
    [Authorize(Policy = "VIEW_SUPPLIER_STATEMENT_REPORT")]
    public async Task<IActionResult> GetSupplierStatement(
        [FromQuery] GetSupplierStatementQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("account-statement")]
    [Authorize(Policy = "VIEW_ACCOUNT_STATEMENT_REPORT")]
    public async Task<IActionResult> GetAccountStatement(
        [FromQuery] GetAccountStatementQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("cashier-variance")]
    [Authorize(Policy = "VIEW_CASHIER_VARIANCE_REPORT")]
    public async Task<IActionResult> GetCashierVariance(
        [FromQuery] GetCashierVarianceQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("audit-voids-and-returns")]
    [Authorize(Policy = "VIEW_AUDIT_REPORTS")]
    public async Task<IActionResult> GetAuditVoidsAndReturns(
        [FromQuery] GetAuditVoidsAndReturnsQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("expiry-alerts")]
    [Authorize(Policy = "VIEW_INVENTORY_REPORTS")]
    public async Task<IActionResult> GetExpiryAlerts(
        [FromQuery] GetExpiryAlertsQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }

    [HttpGet("low-stock-alerts")]
    [Authorize(Policy = "VIEW_INVENTORY_REPORTS")]
    public async Task<IActionResult> GetLowStockAlerts(
        [FromQuery] GetLowStockAlertsQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(query, cancellationToken);
        return HandleResult(result);
    }
}