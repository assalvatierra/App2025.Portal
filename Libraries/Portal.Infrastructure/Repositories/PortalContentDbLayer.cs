using Microsoft.EntityFrameworkCore;
using Portal.Domain.Models;
using Portal.Infrastructure.Data;
using Portal.Domain.Interfaces;

namespace Portal.Infrastructure.Repositories
{
    public class PortalContentDbLayer: IPortalContentDbLayer
    {
        private readonly ApplicationDbContext _context;
        public PortalContentDbLayer(ApplicationDbContext context)
        {
            _context = context;
        }
        public async Task<List<PortalContent>> GetAllAsync()
        {
            return await _context.PortalContent.ToListAsync();
        }

        public async Task<List<PortalContent>> GetContentsByStatusAsync(string status)
        {
            return await _context.PortalContent
                .Where(c => c.Status == status)
                .ToListAsync();
        }
        public async Task<List<PortalContent>> GetContentsByCategoryAsync(List<string> category, string? type)
        {
            var query = _context.PortalContent
                .Include(p => p.PortalContentCategories)
                .ThenInclude(pcc => pcc.PortalCategory)
                .Where(c=>c.Status=="Active")
                .AsQueryable();
            if (category != null && category.Any())
            {
                query = query.Where(c => c.PortalContentCategories.Any(pcc => pcc.PortalCategory != null && category.Contains(pcc.PortalCategory.Name)));
            }
            if (!string.IsNullOrEmpty(type))
            {
                query = query.Where(c => c.PortalContentCategories.Any(pcc => pcc.PortalCategory != null && pcc.PortalCategory.CategoryType == type));
            }
            return await query.ToListAsync();
        }
        public async Task<PortalContent?> GetByIdAsync(int id)
        {
            return await _context.PortalContent.FindAsync(id);
        }

        public async Task<PortalContent?> GetByNameAsync(string name)
        {
            return await _context.PortalContent
                .FirstOrDefaultAsync(c => c.Name == name);
        }
        public async Task UpdateAsync(PortalContent portalContent)
        {
            _context.Entry(portalContent).State = EntityState.Modified;
            await _context.SaveChangesAsync();
        }
        public async Task<PortalContent> AddAsync(PortalContent portalContent)
        {
            _context.PortalContent.Add(portalContent);
            await _context.SaveChangesAsync();
            return portalContent;
        }
        public async Task DeleteAsync(PortalContent portalContent)
        {
            _context.PortalContent.Remove(portalContent);
            await _context.SaveChangesAsync();
        }
        public bool Exists(int id)
        {
            return _context.PortalContent.Any(e => e.Id == id);
        }
    }
}
