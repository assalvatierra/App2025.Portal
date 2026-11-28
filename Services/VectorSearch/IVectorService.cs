using Microsoft.AspNetCore.Mvc;
using Portal.Controllers;
using Portal.Models;
using Portal.Services.VectorSearch.Models;

namespace Portal.Services.VectorSearch
{
    public interface IVectorService
    {
        VectorDbScheduleSettings? GetScheduleSetting();
        JsonResult SetScheduleSetting(VectorDbScheduleDto? model);
        Task<JsonResult> UpdateVectorDatabaseNow();
        Task InitializeVectorCollectionsAsync(CancellationToken cancellationToken = default);
        Task<List<ItemDto>> SearchByVectorAsync(string query);
    }
}
