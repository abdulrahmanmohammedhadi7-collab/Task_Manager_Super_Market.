using Application.Common.Models;
using Application.DTOs.Reports.StatementsReport;
using MediatR;


namespace Application.Features.Reports.Queries.StatmentQueries.GetAccountStatement
{
    public sealed record GetAccountStatementQuery(
    int AccountId,
    DateTime FromDate,
    DateTime ToDate
) : IRequest<Result<AccountStatementReportDto>>;
}
