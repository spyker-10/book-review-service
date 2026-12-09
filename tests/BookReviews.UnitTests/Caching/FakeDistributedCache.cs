using Microsoft.Extensions.Caching.Distributed;

namespace BookReviews.UnitTests.Caching;

internal sealed class FakeDistributedCache : IDistributedCache
{
    public Dictionary<string, byte[]> Entries { get; } = [];

    public Dictionary<string, TimeSpan?> Lifetimes { get; } = [];

    public bool IsDown { get; set; }

    public byte[]? Get(string key)
    {
        ThrowIfDown();

        return Entries.GetValueOrDefault(key);
    }

    public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Get(key));

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
    {
        ThrowIfDown();
        Entries[key] = value;
        Lifetimes[key] = options.AbsoluteExpirationRelativeToNow;
    }

    public Task SetAsync(
        string key,
        byte[] value,
        DistributedCacheEntryOptions options,
        CancellationToken token = default)
    {
        Set(key, value, options);

        return Task.CompletedTask;
    }

    public void Refresh(string key) => ThrowIfDown();

    public Task RefreshAsync(string key, CancellationToken token = default)
    {
        Refresh(key);

        return Task.CompletedTask;
    }

    public void Remove(string key)
    {
        ThrowIfDown();
        Entries.Remove(key);
    }

    public Task RemoveAsync(string key, CancellationToken token = default)
    {
        Remove(key);

        return Task.CompletedTask;
    }

    private void ThrowIfDown()
    {
        if (IsDown)
        {
            throw new InvalidOperationException("The cache is down.");
        }
    }
}
