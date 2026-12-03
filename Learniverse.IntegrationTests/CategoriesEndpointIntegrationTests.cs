using System.Net;
using System.Text.Json;
using Learniverse.Application.Common.Constants;
using Learniverse.Application.Interfaces.Common;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace Learniverse.IntegrationTests;

public sealed class CategoriesEndpointIntegrationTests : IAsyncLifetime
{
    private const string TagVersionKeyPrefix = "cache:tag-version:";

    private readonly ApiIntegrationTestFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _factory.WaitForSqlServerAsync();
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task GetAllCategories_ReturnsOkAndStoresResponseInRedis()
    {
        var cacheService = _factory.Services
            .GetRequiredService<ICacheService>();

        await cacheService.InvalidateTagAsync(
            CategoryCacheKeys.All,
            CancellationToken.None);

        using var response = await _client.GetAsync("/api/categories");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var responseJson = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            JsonValueKind.Array,
            responseJson.RootElement.ValueKind);

        var distributedCache = _factory.Services
            .GetRequiredService<IDistributedCache>();

        var tagVersion = await distributedCache.GetStringAsync(
            $"{TagVersionKeyPrefix}{CategoryCacheKeys.All}");

        Assert.False(string.IsNullOrWhiteSpace(tagVersion));

        var cachedResponse = await distributedCache.GetStringAsync(
            $"{CategoryCacheKeys.All}:tag:{CategoryCacheKeys.All}:{tagVersion}");

        Assert.False(string.IsNullOrWhiteSpace(cachedResponse));
    }
}
