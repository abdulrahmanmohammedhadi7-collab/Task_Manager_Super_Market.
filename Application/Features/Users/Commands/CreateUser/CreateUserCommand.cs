using Application.Common.Models;
using MediatR;

namespace Application.Features.Users.Commands.CreateUser;
public sealed record CreateUserCommand(
    string Username,
    string Password,
    IReadOnlyList<int> RoleIds // دور واحد أو أكثر يُربط بالمستخدم في نفس الطلب لتقليل الـ Network Calls
) : IRequest<Result<int>>;