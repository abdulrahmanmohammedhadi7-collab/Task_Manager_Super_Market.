using Application.Common.Models;
using Application.Interfaces.Models;
using System.Threading.Tasks;


namespace Application.Interfaces.Services
{
    public interface IPromotionCacheService
    {
        Task<PromoLookupsData> GetPromotionsLookupsAsync();
        void ClearCache();
    }
}
