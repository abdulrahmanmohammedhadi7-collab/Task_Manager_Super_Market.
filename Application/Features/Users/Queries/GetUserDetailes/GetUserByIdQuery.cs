using Application.Common.Models;
using Application.DTOs;
using MediatR;
namespace Application.Features.Users.Queries.GetUserDetailes;

public sealed record GetUserByIdQuery(int Id) : IRequest<Result<UserDetalisDto>>;