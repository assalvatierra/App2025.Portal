using Portal.Domain.Models;

namespace Portal.Domain.Interfaces
{
    public interface IPortalConfigurationDbLayer
    {
        public Task<List<PortalConfiguration>?> GetPortalConfigurationByNameAndCodeAsync(string name, string code);
    }
}
