using Domain.Entities;

namespace Application.Interfaces.Services
{
    public interface IJwtProvider
    {
        string GenerateToken(User user, List<string> Permissions);
    }
}