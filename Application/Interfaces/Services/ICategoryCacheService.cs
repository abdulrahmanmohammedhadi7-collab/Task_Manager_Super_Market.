namespace Application.Interfaces.Services
{
    public interface ICategoryCacheService
    {
        // دالة تعطيها رقم القسم، ترجع لك قائمة برقمه وأرقام כל آبائه وأجداده!
        Task<List<int>> GetAncestorsAndSelfAsync(int categoryId);
        void ClearCache();
    }
}
