using Moq;
using Portal.Controllers;
using Portal.DBServices;
using Portal.Models;
using Portal.Services.VectorSearch;
using Portal.Services.VectorSearch.Models;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using Xunit;

namespace Portal.Tests.Services.VectorSearch
{
    public class VectorServiceTests
    {
        private readonly Mock<IDistributedCache> _mockCache;
        private readonly Mock<IVectorSearchService> _mockVectorSearchService;
        private readonly Mock<IPortalItemService> _mockPortalItemService;
        private readonly Mock<IPortalConfigurationService> _mockConfigurationService;
        private readonly VectorService _service;
        private const string VectorDbCacheKey = "VectorDbScheduleSettings";

        public VectorServiceTests()
        {
            _mockCache = new Mock<IDistributedCache>();
            _mockVectorSearchService = new Mock<IVectorSearchService>();
            _mockPortalItemService = new Mock<IPortalItemService>();
            _mockConfigurationService = new Mock<IPortalConfigurationService>();

            var mockLogger = new Mock<ILogger<VectorService>>();
            _service = new VectorService(
                _mockCache.Object,
                mockLogger.Object,
                _mockVectorSearchService.Object,
                _mockPortalItemService.Object,
                _mockConfigurationService.Object);
        }

        #region GetScheduleSetting Tests

        [Fact]
        public void GetScheduleSetting_WithValidCachedData_ReturnsParsedVectorDbScheduleSettings()
        {
            // Arrange
            var expectedSettings = new VectorDbScheduleSettings
            {
                NextSchedule = new DateTime(2024, 12, 31, 10, 0, 0),
                IntervalValue = 24,
                IntervalUnit = "Hours",
                LastModified = new DateTime(2024, 12, 20, 15, 30, 0),
                LastUpdateTriggered = new DateTime(2024, 12, 21, 10, 0, 0)
            };

            var serializedBytes = JsonSerializer.SerializeToUtf8Bytes(expectedSettings);

            _mockCache
                .Setup(x => x.Get(VectorDbCacheKey))
                .Returns(serializedBytes);

            // Act
            var result = _service.GetScheduleSetting();

            // Assert
            Assert.NotNull(result);
            Assert.Equal(expectedSettings.NextSchedule, result.NextSchedule);
            Assert.Equal(expectedSettings.IntervalValue, result.IntervalValue);
            Assert.Equal(expectedSettings.IntervalUnit, result.IntervalUnit);
            Assert.Equal(expectedSettings.LastModified, result.LastModified);
            Assert.Equal(expectedSettings.LastUpdateTriggered, result.LastUpdateTriggered);

            _mockCache.Verify(x => x.Get(VectorDbCacheKey), Times.Once);
        }

        [Fact]
        public void GetScheduleSetting_WithNullCachedData_ReturnsNull()
        {
            // Arrange
            _mockCache
                .Setup(x => x.Get(VectorDbCacheKey))
                .Returns((byte[]?)null);

            // Act
            var result = _service.GetScheduleSetting();

            // Assert
            Assert.Null(result);
            _mockCache.Verify(x => x.Get(VectorDbCacheKey), Times.Once);
        }

        [Fact]
        public void GetScheduleSetting_WithInvalidCachedData_ReturnsNull()
        {
            // Arrange
            var invalidBytes = new byte[] { 0x00, 0x01, 0x02, 0x03 };

            _mockCache
                .Setup(x => x.Get(VectorDbCacheKey))
                .Returns(invalidBytes);

            // Act
            var result = _service.GetScheduleSetting();

            // Assert
            Assert.Null(result);
            _mockCache.Verify(x => x.Get(VectorDbCacheKey), Times.Once);
        }

        [Fact]
        public void GetScheduleSetting_WhenCacheThrowsException_ReturnsNull()
        {
            // Arrange
            _mockCache
                .Setup(x => x.Get(VectorDbCacheKey))
                .Throws(new Exception("Cache operation failed"));

            // Act
            var result = _service.GetScheduleSetting();

            // Assert
            Assert.Null(result);
            _mockCache.Verify(x => x.Get(VectorDbCacheKey), Times.Once);
        }

        [Fact]
        public void GetScheduleSetting_WithComplexObject_ReturnsParsedVectorDbScheduleSettings()
        {
            // Arrange
            var expectedSettings = new VectorDbScheduleSettings
            {
                NextSchedule = new DateTime(2025, 1, 15, 8, 30, 45),
                IntervalValue = 7,
                IntervalUnit = "Days",
                LastModified = new DateTime(2024, 12, 1, 9, 0, 0),
                LastUpdateTriggered = null
            };

            var serializedBytes = JsonSerializer.SerializeToUtf8Bytes(expectedSettings);

            _mockCache
                .Setup(x => x.Get(VectorDbCacheKey))
                .Returns(serializedBytes);

            // Act
            var result = _service.GetScheduleSetting();

            // Assert
            Assert.NotNull(result);
            Assert.Equal(7, result.IntervalValue);
            Assert.Equal("Days", result.IntervalUnit);
            Assert.Null(result.LastUpdateTriggered);
        }

        #endregion

        #region SetScheduleSetting Tests

        [Fact]
        public void SetScheduleSetting_WithValidSettings_ReturnsOneAndSetsCacheData()
        {
            // Arrange
            var settings = new VectorDbScheduleSettings
            {
                NextSchedule = new DateTime(2024, 12, 31, 10, 0, 0),
                IntervalValue = 24,
                IntervalUnit = "Hours",
                LastModified = new DateTime(2024, 12, 20, 15, 30, 0),
                LastUpdateTriggered = new DateTime(2024, 12, 21, 10, 0, 0)
            };

            var dto = new VectorDbScheduleDto
            {
                NextSchedule = settings.NextSchedule,
                IntervalValue = settings.IntervalValue,
                IntervalUnit = settings.IntervalUnit
            };

            // Act
            var result = _service.SetScheduleSetting(dto);

            // Assert
            Assert.NotNull(result.Value);
            var successProperty = result.Value?.GetType().GetProperty("success");
            Assert.NotNull(successProperty);
            var successValue = successProperty?.GetValue(result.Value);
            Assert.True((bool?)successValue ?? false);
            _mockCache.Verify(
                x => x.Set(
                    VectorDbCacheKey,
                    It.Is<byte[]>(b => b != null && b.Length > 0),
                    It.IsAny<DistributedCacheEntryOptions>()),
                Times.Once);
        }

        [Fact]
        public void SetScheduleSetting_WithMinimalSettings_ReturnsOneAndSetsCacheData()
        {
            // Arrange
            var settings = new VectorDbScheduleSettings
            {
                NextSchedule = new DateTime(2025, 1, 1),
                IntervalValue = 1,
                IntervalUnit = "Minutes",
                LastModified = DateTime.UtcNow,
                LastUpdateTriggered = null
            };

            var dto = new VectorDbScheduleDto
            {
                NextSchedule = settings.NextSchedule,
                IntervalValue = settings.IntervalValue,
                IntervalUnit = settings.IntervalUnit
            };

            // Act
            var result = _service.SetScheduleSetting(dto);

            // Assert
            Assert.NotNull(result.Value);
            var successProperty = result.Value?.GetType().GetProperty("success");
            Assert.NotNull(successProperty);
            var successValue = successProperty?.GetValue(result.Value);
            Assert.True((bool?)successValue ?? false);
            _mockCache.Verify(
                x => x.Set(
                    VectorDbCacheKey,
                    It.Is<byte[]>(b => b != null && b.Length > 0),
                    It.IsAny<DistributedCacheEntryOptions>()),
                Times.Once);
        }

        [Fact]
        public void SetScheduleSetting_WhenCacheThrowsException_ReturnsZero()
        {
            // Arrange
            var settings = new VectorDbScheduleSettings
            {
                NextSchedule = new DateTime(2024, 12, 31, 10, 0, 0),
                IntervalValue = 24,
                IntervalUnit = "Hours",
                LastModified = DateTime.UtcNow,
                LastUpdateTriggered = null
            };

            var dto = new VectorDbScheduleDto
            {
                NextSchedule = settings.NextSchedule,
                IntervalValue = settings.IntervalValue,
                IntervalUnit = settings.IntervalUnit
            };

            _mockCache
                .Setup(x => x.Set(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<DistributedCacheEntryOptions>()))
                .Throws(new Exception("Cache operation failed"));

            // Act
            var result = _service.SetScheduleSetting(dto);

            // Assert
            Assert.NotNull(result.Value);
            var successProperty = result.Value?.GetType().GetProperty("success");
            Assert.NotNull(successProperty);
            var successValue = successProperty?.GetValue(result.Value);
            Assert.False((bool?)successValue ?? true);
        }

        [Fact]
        public void SetScheduleSetting_PreservesAllSettingsProperties()
        {
            // Arrange
            var settings = new VectorDbScheduleSettings
            {
                NextSchedule = new DateTime(2025, 6, 15, 14, 30, 0),
                IntervalValue = 30,
                IntervalUnit = "Minutes",
                LastModified = new DateTime(2024, 12, 10, 8, 0, 0),
                LastUpdateTriggered = new DateTime(2024, 12, 10, 10, 15, 0)
            };

            var dto = new VectorDbScheduleDto
            {
                NextSchedule = settings.NextSchedule,
                IntervalValue = settings.IntervalValue,
                IntervalUnit = settings.IntervalUnit
            };

            byte[]? capturedBytes = null;

            _mockCache
                .Setup(x => x.Set(
                    VectorDbCacheKey,
                    It.IsAny<byte[]>(),
                    It.IsAny<DistributedCacheEntryOptions>()))
                .Callback<string, byte[], DistributedCacheEntryOptions>((key, bytes, options) =>
                {
                    capturedBytes = bytes;
                });

            // Act
            var result = _service.SetScheduleSetting(dto);

            // Assert
            Assert.NotNull(result.Value);
            var successProperty = result.Value?.GetType().GetProperty("success");
            Assert.NotNull(successProperty);
            var successValue = successProperty?.GetValue(result.Value);
            Assert.True((bool?)successValue ?? false);
            Assert.NotNull(capturedBytes);

            // Verify serialized and deserialized data matches
            var deserializedSettings = JsonSerializer.Deserialize<VectorDbScheduleSettings>(capturedBytes);
            Assert.Equal(settings.NextSchedule, deserializedSettings?.NextSchedule);
            Assert.Equal(settings.IntervalValue, deserializedSettings?.IntervalValue);
            Assert.Equal(settings.IntervalUnit, deserializedSettings?.IntervalUnit);
            // LastModified is set to DateTime.UtcNow by the service, so verify it's close to now (within 5 seconds)
            Assert.NotNull(deserializedSettings?.LastModified);
            Assert.True((DateTime.UtcNow - deserializedSettings.LastModified).TotalSeconds < 5);
            // Note: LastUpdateTriggered is not set by SetScheduleSetting method, it remains null unless explicitly set
            // This test verifies that other properties are preserved correctly
        }

        #endregion

        #region Integration Tests

        [Fact]
        public void SetScheduleSetting_ThenGetScheduleSetting_ReturnsMatchingData()
        {
            // Arrange
            var originalSettings = new VectorDbScheduleSettings
            {
                NextSchedule = new DateTime(2025, 3, 20, 12, 0, 0),
                IntervalValue = 12,
                IntervalUnit = "Hours",
                LastModified = DateTime.UtcNow,
                LastUpdateTriggered = null
            };

            byte[]? serializedData = null;

            // Setup: Capture the data when Set is called
            _mockCache
                .Setup(x => x.Set(VectorDbCacheKey, It.IsAny<byte[]>(), It.IsAny<DistributedCacheEntryOptions>()))
                .Callback<string, byte[], DistributedCacheEntryOptions>((key, bytes, options) =>
                {
                    serializedData = bytes;
                });

            // Setup: Return captured data when Get is called
            _mockCache
                .Setup(x => x.Get(VectorDbCacheKey))
                .Returns(() => serializedData);

            var dto = new VectorDbScheduleDto
            {
                NextSchedule = originalSettings.NextSchedule,
                IntervalValue = originalSettings.IntervalValue,
                IntervalUnit = originalSettings.IntervalUnit
            };

            // Act
            var setResult = _service.SetScheduleSetting(dto);
            var getResult = _service.GetScheduleSetting();

            // Assert
            Assert.NotNull(setResult.Value);
            var successProperty = setResult.Value?.GetType().GetProperty("success");
            Assert.NotNull(successProperty);
            var successValue = successProperty?.GetValue(setResult.Value);
            Assert.True((bool?)successValue ?? false);
            Assert.NotNull(getResult);
            Assert.Equal(originalSettings.IntervalValue, getResult.IntervalValue);
            Assert.Equal(originalSettings.IntervalUnit, getResult.IntervalUnit);
            Assert.Equal(originalSettings.NextSchedule, getResult.NextSchedule);
        }

        #endregion
    }
}
