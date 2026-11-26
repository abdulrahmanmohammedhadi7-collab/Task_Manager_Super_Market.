using Application.Common.Models;
using Application.DTOs.Users_Roles;
using MediatR;
namespace Application.Features.Users.Queries.GetUserDetailes;

public sealed record GetUserByIdQuery(int UserId) : IRequest<Result<UserDetailsDto>>;