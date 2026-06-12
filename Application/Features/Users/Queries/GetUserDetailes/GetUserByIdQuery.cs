using Application.DTOs;
using MediatR;
namespace Application.Features.Users.Queries.GetUserDetailes;

public record GetUserByIdQuery(int Id) : IRequest<UserDetalisDto>;