using Application.Common.Models;
using Application.DTOs;
using Application.DTOs.Users_Roles;
using MediatR;

namespace Application.Features.Users.Queries.GetAllUser;

public sealed record GetUsersQuery(bool? IsActive = null)
    : IRequest<Result<IReadOnlyList<UserListItemDto>>>;