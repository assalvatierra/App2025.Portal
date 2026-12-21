using Microsoft.SemanticKernel;
using Portal.DBServices;
using System.ComponentModel;
using System.Text.Json;

namespace Portal.Services.SemanticKernelPlugins
{
    public class ProductsPlugin
    {
        private readonly IPortalItemService _portalItemService;
        private readonly IPortalCategoryServices _portalCategoryService;
        private readonly IPortalConfigurationService _portalConfigurationService;


        public ProductsPlugin(
            IPortalItemService portalItemService,
            IPortalCategoryServices portalCategoryService,
            IPortalConfigurationService portalConfigurationService
            )
        {
            _portalItemService = portalItemService;
            _portalCategoryService = portalCategoryService;
            _portalConfigurationService = portalConfigurationService;
        }

        [KernelFunction("get_product_categories")]
        [Description("Gets a list of available Product categories."+
            "Use CategoryName in this list for parameter of get_products function.")]
        public async Task<string> GetProductCategories()
        {
            // Get CategoryType from configuration
            var datafilter = await _portalConfigurationService.GetDatafilter("HomePage", "ProductCategories", "Product");
            string categoryType = datafilter.DataFilter;

            // Implementation to retrieve product categories
            var categories = await _portalCategoryService.GetAllByStatusAsync("Active");

            // fetch categories for the configured type
            var productCategories = categories
                .Where(c => c.PortalCategory?.CategoryType == categoryType)
                .Select(c => new
                {
                    CategoryName = c.PortalCategory?.Name,
                    CategoryType = c.PortalCategory?.CategoryType,
                    Title = c.Title,
                    Description = c.Description,
                    SeoTitle = c.SeoTitle,
                    SeoDescription = c.SeoDescription,
                    PageUrl = c.PageUrl
                });

            return JsonSerializer.Serialize(productCategories);
        }

        [KernelFunction("get_products")]
        [Description(
            "Gets a list of available products along with prices and passenger and cargo/luggage capacities." +
            "Use optional parameter (CategoryName) to filter the results, by Category or Type, if needed." 
            )]
        public async Task<string> GetProducts(
            [Description("Use CategoryName from get_product_categories function")]
            string? CategoryName)
        {
            string sCat = CategoryName ?? "";
            try
            {
                // Get CategoryType from configuration
                var datafilter = await _portalConfigurationService.GetDatafilter("HomePage", "ProductCategories", "Product");
                string categoryType = datafilter.DataFilter;

                // Implementation to retrieve products
                var items = (await _portalItemService.GetItemsByCategory(sCat, categoryType));

                var products = items.Select(p=>
                        new { 
                            Name = p.PortalItem?.Name ?? string.Empty,
                            Description = p.PortalItem?.Description ?? string.Empty,
                            Title = p.Title ?? string.Empty,
                            LongDescription = p.Description ?? string.Empty,
                            Specification = p.PortalItem?.PortalItemSpecs?.Select(s => s.JsonData ?? string.Empty),
                            PriceConfiguration = p.PortalItem?.PortalItemPrices?.Select(s => 
                            new {
                                Price = s.BasePrice,
                                Currency = s.BaseCurrency,
                                Unit = s.BaseUnit,
                                ValidFrom = s.ValidFrom,
                                ValidTo = s.ValidTo
                            })
                        }   
                    );
                string sdata = JsonSerializer.Serialize(products);
                return sdata;
            }
            catch (Exception ex)
            {
                // Handle exceptions
                return $"Error retrieving products: {ex.Message}";
            }
        }


    }
}
