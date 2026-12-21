using Portal.Domain.Models;

namespace Portal.DBServices
{
    public record DatafilterResult(string DataFilter, string? Title);

    public interface IPortalConfigurationService
    {
        public Task<List<PortalConfiguration>?> GetPortalConfigurationByNameAsync(string name);
        public Task<string> GetPortalAdminEmail();
        public Task<DatafilterResult> GetDatafilter(string configName, string section, string defaultValue, string defaultTitle = "");

    }
}
