using Application.Common.Models;
using MediatR;

namespace Application.Features.Users.Commands.UpdateUser;


public sealed record UpdateUserCommand(
    int UserId,
    string Username,
    IReadOnlyList<int> RoleIds // القائمة النهائية لأدوار المستخدم (تتم مزامنتها دفعة واحدة)
) : IRequest<Result<bool>>;