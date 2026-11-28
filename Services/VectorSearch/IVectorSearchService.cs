using Portal.Services.VectorSearch.Models;
using Portal.Models;

namespace Portal.Services.VectorSearch
{
    /// <summary>
    /// Defines the contract for interacting with a vector database used for semantic search.
    /// Implementations are responsible for managing collections, loading/upserting data,
    /// and performing keyword or vector-based similarity search.
    /// </summary>
    public interface IVectorSearchService
    {
        Task InitializeCollection(string collectionName, CancellationToken cancellationToken = default);
        Task LoadPortalItems(string collectionName, List<ItemDto> itemDtos, CancellationToken cancellationToken = default);
        Task LoadData(string collectionName, IEnumerable<VectorRecord> records, CancellationToken cancellationToken = default);
        Task Upsert(string collectionName, IEnumerable<VectorRecord> records, CancellationToken cancellationToken = default);
        Task<List<VectorSearchResult>> SearchByKeyword(VectorSearchRequest request, CancellationToken cancellationToken = default);
        Task<List<VectorSearchResult>> SearchByVector(VectorSearchRequest request, CancellationToken cancellationToken = default);
    }
}
