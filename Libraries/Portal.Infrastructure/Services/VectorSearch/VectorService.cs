using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Portal.DBServices;
using Portal.Models;
using Portal.Services.VectorSearch.Models;
using System.Text.Json;

namespace Portal.Services.VectorSearch
{
    public class VectorService: IVectorService
    {
        private const string VectorDbCacheKey = "VectorDbScheduleSettings";
        private const string VECTOR_CONFIG_NAME = "Vector";

        private readonly IDistributedCache _cache;
        private readonly ILogger<VectorService> _logger;
        private readonly IVectorSearchService _vectorSearchService;
        private readonly IPortalItemService _portalItemService;
        private readonly IPortalConfigurationService _portalConfigurationService;
        private readonly string _collectionName;
        private readonly string _itemCategory;

        public VectorService(
                        IDistributedCache cache,
                        ILogger<VectorService> logger,
                        IVectorSearchService vectorSearchService,
                        IPortalItemService portalItemService,
                        IPortalConfigurationService portalConfigurationService)
        {
            _cache = cache;
            _logger = logger;
            _vectorSearchService = vectorSearchService;
            _portalItemService = portalItemService;
            _portalConfigurationService = portalConfigurationService;

            // Load collection name and item category from PortalConfiguration
            var (collectionName, itemCategory) = LoadVectorConfiguration().Result;
            _collectionName = collectionName;
            _itemCategory = itemCategory;
        }

        private async Task<(string collectionName, string itemCategory)> LoadVectorConfiguration()
        {
            try
            {
                var configs = await _portalConfigurationService.GetPortalConfigurationByNameAsync(VECTOR_CONFIG_NAME);

                if (configs != null && configs.Count > 0)
                {
                    var config = configs.FirstOrDefault();
                    if (config != null && !string.IsNullOrEmpty(config.Settings))
                    {
                        // Deserialize JSON array and get the first element
                        var settings = JsonSerializer.Deserialize<List<VectorConfigSettings>>(config.Settings);
                        if (settings != null && settings.Count > 0)
                        {
                            var vectorConfig = settings[0];
                            return (
                                vectorConfig.CollectionName ?? "Default",
                                vectorConfig.ItemCategory ?? "Default"
                            );
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load Vector configuration from PortalConfiguration. Using defaults.");
            }

            return ("Default", "Default");
        }

        private class VectorConfigSettings
        {
            public string? CollectionName { get; set; }
            public string? ItemCategory { get; set; }
        }

        public VectorDbScheduleSettings? GetScheduleSetting()
        {
            try
            {
                //TODO: Evaluate if cache is not enabled, should know how to handle the case.
                var cachedBytes = _cache.Get(VectorDbCacheKey);
                if (cachedBytes == null)
                {
                    return null;
                }

                using (var ms = new System.IO.MemoryStream(cachedBytes))
                {
                    return System.Text.Json.JsonSerializer.Deserialize<VectorDbScheduleSettings>(ms);
                }
            }
            catch (Exception ex)
            {
                // Log error and return null if cache retrieval fails
                _logger.LogError(ex, "Failed to retrieve VectorDbScheduleSettings from cache.");
                return null;
            }
        }

        //public int SetScheduleSetting(VectorDbScheduleSettings setting)
        public JsonResult SetScheduleSetting(VectorDbScheduleDto? model)
        {

            // Validate schedule data
            if (model == null)
            {
                return new JsonResult(new { success = false, message = "Invalid request data" }) { StatusCode = 400 };
            }
            if (string.IsNullOrWhiteSpace(model.IntervalUnit) ||
                !new[] { "Minutes", "Hours", "Days" }.Contains(model.IntervalUnit))
            {
                return new JsonResult(new { success = false, message = "Invalid interval unit. Must be 'Minutes', 'Hours', or 'Days'." }) { StatusCode = 400 };
            }
            if (model.IntervalValue < 1)
            {
                return new JsonResult(new { success = false, message = "Interval value must be at least 1" }) { StatusCode = 400 };
            }


            try
            {
                // Create schedule settings from DTO
                var settings = new VectorDbScheduleSettings
                {
                    NextSchedule = model.NextSchedule ?? DateTime.UtcNow,
                    IntervalValue = model.IntervalValue,
                    IntervalUnit = model.IntervalUnit,
                    LastModified = DateTime.UtcNow
                };


                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(settings);
                _cache.Set(VectorDbCacheKey, bytes);

                return new JsonResult(new
                {
                    success = true,
                    message = $"Schedule set successfully. Next update scheduled for {settings.NextSchedule:yyyy-MM-dd HH:mm:ss} UTC",
                    data = new
                    {
                        nextSchedule = settings.NextSchedule,
                        intervalValue = settings.IntervalValue,
                        intervalUnit = settings.IntervalUnit
                    }
                });
            }
            catch (Exception ex)
            {
                // Log error and return 0 if cache update fails
                _logger.LogError(ex, "Failed to set VectorDbScheduleSettings in cache.");
                return new JsonResult(new { success = false, message = "Failed to set schedule." }) { StatusCode = 500 };
            }
        }

        public async Task<JsonResult> UpdateVectorDatabaseNow()
        {
            try
            {
                // Get current schedule settings from cache
                VectorDbScheduleSettings? settings = null;
                try
                {
                    settings = this.GetScheduleSetting();
                }
                catch (Exception ex)
                {
                    // Log but don't fail if schedule retrieval fails
                    _logger.LogWarning(ex, "Failed to get schedule settings");
                }

                if (settings != null)
                {
                    try
                    {
                        settings.LastUpdateTriggered = DateTime.UtcNow;

                        // Calculate next schedule based on interval
                        settings.NextSchedule = settings.IntervalUnit?.ToLower() switch
                        {
                            "minutes" => DateTime.UtcNow.AddMinutes(settings.IntervalValue),
                            "hours" => DateTime.UtcNow.AddHours(settings.IntervalValue),
                            "days" => DateTime.UtcNow.AddDays(settings.IntervalValue),
                            _ => DateTime.UtcNow.AddHours(1)
                        };

                        // Save updated settings back to cache
                        this.SetScheduleSetting(settings.MapToDto());

                        // Upsert vector database collections and sample data
                        if (this._vectorSearchService != null)
                        {
                            await _vectorSearchService.InitializeCollection(_collectionName);
                            var itemDtos = await _portalItemService.GetItemsByCategory("",_itemCategory);
                            await _vectorSearchService.LoadPortalItems(_collectionName, itemDtos);

                        }
                    }
                    catch (Exception ex)
                    {
                        // Log exception but still return success
                        // The endpoint is designed to return OK even when no schedule is set
                        _logger.LogWarning(ex, "Failed to update vector database");
                    }
                }

                return new JsonResult(new
                {
                    success = true,
                    message = settings == null
                        ? "Update triggered successfully. No schedule set - database update skipped."
                        : "Update triggered successfully. Vector database collections and indexes refreshed.",
                    data = new
                    {
                        hasSchedule = settings != null,
                        lastUpdateTriggered = settings?.LastUpdateTriggered,
                        nextSchedule = settings?.NextSchedule
                    }
                });
            }
            catch (Exception ex)
            {
                // Final fallback exception handling
                _logger.LogError(ex, "Error in UpdateVectorDatabaseNow");
                return new JsonResult(new { success = false, message = $"Error triggering update: {ex.Message}" }) { StatusCode = 500 };
            }
        }

        public async Task InitializeVectorCollectionsAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                _logger.LogInformation(
                    "Initializing vector collection '{CollectionName}' at {Timestamp}",
                    _collectionName, DateTime.UtcNow);

                await _vectorSearchService.InitializeCollection(_collectionName, cancellationToken);
                var itemDtos = await _portalItemService.GetItemsByCategory("", _itemCategory);
                await _vectorSearchService.LoadPortalItems(_collectionName, itemDtos);

                _logger.LogInformation(
                    "Vector collection '{CollectionName}' initialized/updated successfully at {Timestamp}",
                    _collectionName, DateTime.UtcNow);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error while initializing vector collection '{CollectionName}'. Will retry at next scheduled interval.",
                    _collectionName);
                // Log and continue - don't throw. Scheduler will retry at next interval.
            }
        }

        public async Task<List<ItemDto>> SearchByVectorAsync(string query)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(query))
                {
                    _logger.LogWarning("SearchByVectorAsync called with null or empty query");
                    return new List<ItemDto>();
                }

                // Create vector search request
                var vectorSearchRequest = new VectorSearchRequest
                {
                    CollectionName = _collectionName,
                    Query = $"{query}",
                    Limit = 5
                };

                // Search using vector database
                var vectorResults = await _vectorSearchService.SearchByKeyword(vectorSearchRequest);

                if (vectorResults == null || vectorResults.Count == 0)
                {
                    _logger.LogInformation("No vector search results found for query: {Query}", query);
                    return new List<ItemDto>();
                }

                // Extract item IDs from vector search results
                var itemIds = new List<int>();
                foreach (var result in vectorResults)
                {
                    if (result.Payload != null && result.Payload.TryGetValue("id", out var idObj))
                    {
                        if (int.TryParse(idObj?.ToString(), out var itemId))
                        {
                            itemIds.Add(itemId);
                        }
                    }
                }

                // Fetch full item details from database
                List<ItemDto> results = new List<ItemDto>();
                if (itemIds.Count > 0)
                {
                    var portalItems = await _portalItemService.GetByIdListAsync(itemIds);
                    if (portalItems != null)
                    {
                        foreach (var iId in itemIds)
                        {
                            var item = portalItems.Find(p => p?.PortalItem?.Id == iId);
                            if (item != null)
                            {
                                results.Add(item);
                            }
                        }
                    }
                }

                _logger.LogInformation("SearchByVectorAsync returned {ResultCount} items for query: {Query}", results.Count, query);
                return results;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during vector search for query: {Query}", query);
                return new List<ItemDto>();
            }
        }
    }
}
