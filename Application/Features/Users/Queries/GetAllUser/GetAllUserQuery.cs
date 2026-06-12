using Application.DTOs;
using MediatR;

namespace Application.Features.Users.Queries.GetAllUser;

public sealed record GetAllUserQuery() : IRequest<IReadOnlyList<UserDto>>;