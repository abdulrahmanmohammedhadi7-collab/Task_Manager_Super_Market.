using Application.Common.Models;
using MediatR;

namespace Application.Features.Users.Commands.ChangePassword;
public sealed record ChangePasswordCommand(string OldPassword, string NewPassword) : IRequest<Result<bool>>;