using Portal.Domain.Models;
using Portal.Models;

namespace Portal.DBLayer
{
    public interface IPortalContentDbLayer
    {
        Task<List<PortalContent>> GetAllAsync();
        Task<List<PortalContent>> GetContentsByStatusAsync(string status);
        Task<List<PortalContent>> GetContentsByCategoryAsync(List<string> category, string? type);
        Task<PortalContent?> GetByIdAsync(int id);
        Task<PortalContent?> GetByNameAsync(string name);
        Task UpdateAsync(PortalContent portalContent);
        Task<PortalContent> AddAsync(PortalContent portalContent);
        Task DeleteAsync(PortalContent portalContent);
        bool Exists(int id);
    }
}
