using Application.Common.Models;
using MediatR;


namespace Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CancelPurchaseReturn
{
    public sealed record CancelPurchaseReturnCommand(
        int PurchaseReturnId,
        string? Reason = null
    ) : IRequest<Result<bool>>;
}
