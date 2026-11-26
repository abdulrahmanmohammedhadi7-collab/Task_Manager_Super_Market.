using Application.Common.Models;
using Application.DTOs.TransferOrders;
using MediatR;

namespace Application.Features.TransferOrders.Queries.GetTransferOrderDetails
{
    public sealed record GetTransferOrderDetailsQuery(
    int? TransferId = null,
    string? TransferNumber = null
) : IRequest<Result<TransferOrderFullDetailsDto>>;
}
