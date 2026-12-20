using Microsoft.EntityFrameworkCore;
using Portal.Domain.Models;
using Portal.Infrastructure.Data;
using Portal.Domain.Interfaces;

namespace Portal.Infrastructure.Repositories
{
    public class PortalConfigurationDbLayer : IPortalConfigurationDbLayer
    {
        private readonly ApplicationDbContext _context;
        public PortalConfigurationDbLayer(ApplicationDbContext context)
        {
            _context = context;
        }
        public async Task<List<PortalConfiguration>?> GetPortalConfigurationByNameAndCodeAsync(string name, string code)
        {
            //return portal configurations that match the name and code
            return await _context.PortalConfiguration
                .Where(pc => pc.Name == name && pc.SysCode == code)
                .ToListAsync();
        }

    }
}
