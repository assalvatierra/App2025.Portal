using App2025.Portal.Models;
using Portal.Domain.Interfaces;
using Portal.Services;

namespace Portal.Infrastructure.Services
{
    public class CtaBoxService : ICtaBoxService
    {
        private const string PORTAL_CODE = "PORTAL";
        private const string CTA_BOX_CONFIG_NAME = "CtaBox";

        private readonly IPortalConfigurationDbLayer _portalConfigurationDbLayer;
        private readonly ILogger<CtaBoxService> _logger;

        public CtaBoxService(IPortalConfigurationDbLayer portalConfigurationDbLayer, ILogger<CtaBoxService> logger)
        {
            _portalConfigurationDbLayer = portalConfigurationDbLayer;
            _logger = logger;
        }

        /// <summary>
        /// Retrieves CTA Box configuration from the database and deserializes it
        /// </summary>
        public async Task<CtaBoxViewModel> GetCtaBoxInfoAsync()
        {
            try
            {
                var configs = await _portalConfigurationDbLayer.GetPortalConfigurationByNameAndCodeAsync(
                    CTA_BOX_CONFIG_NAME,
                    PORTAL_CODE);

                if (configs == null || configs.Count == 0)
                {
                    return new CtaBoxViewModel();
                }

                var config = configs.FirstOrDefault();
                if (config == null || string.IsNullOrEmpty(config.Settings))
                {
                    return new CtaBoxViewModel();
                }

                return CtaBoxJsonHelper.FromJson(config.Settings);
            }
            catch (Exception ex)
            {
                _logger.LogError("Error retrieving CTA Box configuration: {Message}", ex.Message);
                return new CtaBoxViewModel();
            }
        }
    }
}
