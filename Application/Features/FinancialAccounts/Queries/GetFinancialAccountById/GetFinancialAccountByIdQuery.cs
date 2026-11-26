using Application.Common.Models;
using Application.DTOs.FinancialAccounts;
using MediatR;


namespace Application.Features.FinancialAccounts.Queries.GetFinancialAccountById
{
    public sealed record GetFinancialAccountByIdQuery(int AccountId) : IRequest<Result<FinancialAccountDetailsDto>>;
}
