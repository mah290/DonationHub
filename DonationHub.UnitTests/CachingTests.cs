using DonationHub.Application.Common;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Application.Features.Campaigns.GetCampaigns;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Enums;
using DonationHub.Infrastructure.Caching;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace DonationHub.UnitTests;

internal sealed class NoCache : ICacheService
{
    public static readonly NoCache Instance = new();

    public Task<T?> GetOrCreateAsync<T>(string group, string key, CachePolicy policy,
        Func<CancellationToken, Task<T?>> factory, CancellationToken ct) where T : class => factory(ct);

    public Task InvalidateAsync(string group, CancellationToken ct = default) => Task.CompletedTask;
}

public class CacheKeysTests
{
    private static string Key(string lang = "en", string? search = null, Guid? cat = null, int page = 1,
        CampaignStatus status = CampaignStatus.Active, CampaignSortBy sort = CampaignSortBy.CreatedAt) =>
        CacheKeys.CampaignList(lang, page, 20, cat, status, search, sort, SortDirection.Desc);

    [Fact]
    public void Language_IsPartOfTheKey() => Key("en").Should().NotBe(Key("ar"));

    [Fact]
    public void EveryQueryParameter_ChangesTheKey()
    {
        var baseKey = Key();

        new[]
        {
            Key(search: "water"), Key(cat: Guid.NewGuid()), Key(page: 2),
            Key(status: CampaignStatus.Completed), Key(sort: CampaignSortBy.EndDate)
        }.Should().OnlyContain(k => k != baseKey).And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void Search_IsNormalized() => Key(search: "  Water ").Should().Be(Key(search: "water"));

    [Fact]
    public void Key_ContainsReadableParts() =>
        Key("ar", "x").Should().Contain(":ar:").And.Contain("page=1").And.Contain("size=20")
            .And.Contain("status=Active").And.Contain("search=x").And.Contain("sort=CreatedAt-Desc");
}

public class MemoryCacheServiceTests
{
    private readonly MemoryCacheService _sut = new(new MemoryCache(new MemoryCacheOptions()));
    private static readonly CachePolicy Policy = new(TimeSpan.FromMinutes(5));

    private Task<string?> Get(string group, string key, Func<string> make, ref int calls)
    {
        var counter = calls;
        calls++;
        return _sut.GetOrCreateAsync<string>(group, key, Policy, _ => Task.FromResult<string?>(make()), default);
    }

    [Fact]
    public async Task SecondCall_IsServedFromCache()
    {
        var calls = 0;
        Task<string?> Run() => _sut.GetOrCreateAsync<string>("g", "k", Policy,
            _ => { calls++; return Task.FromResult<string?>("v"); }, default);

        await Run();
        await Run();

        calls.Should().Be(1);
    }

    [Fact]
    public async Task Invalidate_EvictsOnlyThatGroup()
    {
        int a = 0, b = 0;
        Task Run(string g, Action hit) => _sut.GetOrCreateAsync<string>(g, "k", Policy,
            _ => { hit(); return Task.FromResult<string?>("v"); }, default);

        await Run("a", () => a++); await Run("b", () => b++);
        await _sut.InvalidateAsync("a");
        await Run("a", () => a++); await Run("b", () => b++);

        a.Should().Be(2); 
        b.Should().Be(1);   
    }

    [Fact]
    public async Task NullFromFactory_IsNotCached()
    {
        var calls = 0;
        Task Run() => _sut.GetOrCreateAsync<string>("g", "k", Policy,
            _ => { calls++; return Task.FromResult<string?>(null); }, default);

        await Run(); await Run();

        calls.Should().Be(2);
    }

    [Fact]
    public async Task FailedResults_AreNotCached()
    {
        var calls = 0;
        Task<Result<string>> Run() => _sut.GetOrCreateResultAsync<string>("g", "k", Policy,
            _ => { calls++; return Task.FromResult(Result<string>.Failure(CampaignErrors.NotFound())); }, default);

        var first = await Run(); await Run();

        first.Error.Code.Should().Be("Campaign.NotFound");
        calls.Should().Be(2);
    }
}

public class DistributedCacheServiceTests
{
    private static readonly CachePolicy Policy = new(TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(1));

    private static DistributedCacheService Create(IDistributedCache? cache = null) => new(
        cache ?? new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
        NullLogger<DistributedCacheService>.Instance);

    private static PagedList<CampaignListItemDto> Page() => new(
        [new CampaignListItemDto(Guid.NewGuid(), "Well", "Desc", 1000m, 250m, 25m, 9,
            new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc), Guid.NewGuid(), null, CampaignStatus.Active)],
        1, 20, 1);

    [Fact]
    public async Task Value_SurvivesJsonRoundTrip_AndSecondCallSkipsFactory()
    {
        var sut = Create();
        var calls = 0;
        var original = Page();
        Task<PagedList<CampaignListItemDto>?> Run() => sut.GetOrCreateAsync("campaigns", "k", Policy,
            _ => { calls++; return Task.FromResult<PagedList<CampaignListItemDto>?>(original); }, default);

        await Run();
        var cached = await Run();

        calls.Should().Be(1);
        cached!.Items.Should().BeEquivalentTo(original.Items);
        (cached.Page, cached.PageSize, cached.TotalCount, cached.TotalPages).Should().Be((1, 20, 1, 1));
    }

    [Fact]
    public async Task Invalidate_ForcesAReload()
    {
        var sut = Create();
        var calls = 0;
        Task Run() => sut.GetOrCreateAsync<string>("campaigns", "k", Policy,
            _ => { calls++; return Task.FromResult<string?>("v"); }, default);

        await Run();
        await sut.InvalidateAsync("campaigns");
        await Run();

        calls.Should().Be(2);
    }

    [Fact]
    public async Task WhenRedisIsDown_ReadsFallBackToTheFactory()
    {
        var broken = new Mock<IDistributedCache>();
        broken.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("redis down"));
        broken.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<byte[]>(),
                It.IsAny<DistributedCacheEntryOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("redis down"));

        var value = await Create(broken.Object).GetOrCreateAsync<string>(
            "g", "k", Policy, _ => Task.FromResult<string?>("from-db"), default);

        value.Should().Be("from-db");
    }
}

public class CampaignListCachingTests
{
    private readonly DateTime _now = TestData.Start.UtcDateTime;
    private readonly Mock<IReadDbContext> _read = new();
    private readonly MemoryCacheService _cache = new(new MemoryCache(new MemoryCacheOptions()));
    private readonly GetCampaignsQueryHandler _sut;

    public CampaignListCachingTests()
    {
        var campaigns = new List<Campaign>
        {
            Campaign.Create("حملة", "Campaign", "", "", 1000m, _now.AddDays(5),
                Guid.NewGuid(), Guid.NewGuid(), _now)
        };
        _read.Setup(r => r.Campaigns).Returns(campaigns.AsQueryable());

        _sut = new(_read.Object, new InMemoryQueryExecutor(), TestData.NewClock(),
            _cache, Options.Create(new CacheOptions()));
    }

    private async Task<string> TitleFor(string language) =>
        (await _sut.Handle(new GetCampaignsQuery { Language = language }, CancellationToken.None))
            .Value.Items[0].Title;

    [Fact]
    public async Task SameRequest_HitsTheDatabaseOnce()
    {
        await TitleFor("en");
        await TitleFor("en");

        _read.Verify(r => r.Campaigns, Times.Once);
    }

    [Fact]
    public async Task ArabicAndEnglish_NeverShareACacheEntry()
    {
        (await TitleFor("en")).Should().Be("Campaign");
        (await TitleFor("ar")).Should().Be("حملة");     
        (await TitleFor("en")).Should().Be("Campaign");

        _read.Verify(r => r.Campaigns, Times.Exactly(2));
    }

    [Fact]
    public async Task AfterInvalidation_TheNextRequestReloads()
    {
        await TitleFor("en");

        await _cache.InvalidateAsync(CacheKeys.CampaignsGroup);
        await TitleFor("en");

        _read.Verify(r => r.Campaigns, Times.Exactly(2));
    }
}