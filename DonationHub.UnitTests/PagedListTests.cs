using DonationHub.Application.Common;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Application.Features.Campaigns.GetCampaigns;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Enums;
using FluentAssertions;
using Moq;

namespace DonationHub.UnitTests;

public class PagedListTests
{
    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    [InlineData(101, 50, 3)]
    public void TotalPages_RoundsUp(int total, int size, int expected)
        => new PagedList<int>([], 1, size, total).TotalPages.Should().Be(expected);

    [Fact]
    public void Map_KeepsPagingInfo()
    {
        var mapped = new PagedList<int>([1, 2], 2, 2, 7).Map(i => i * 10);

        mapped.Items.Should().Equal(10, 20);
        (mapped.Page, mapped.PageSize, mapped.TotalCount).Should().Be((2, 2, 7));
    }
}

public class CampaignListQueryValidatorTests
{
    private readonly GetCampaignsQueryValidator _sut = new();

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 51)]      // أكتر من الحد الأقصى 50
    [InlineData(-1, 20)]
    public void InvalidPaging_IsRejected(int page, int size)
        => _sut.Validate(new GetCampaignsQuery { Page = page, PageSize = size }).IsValid.Should().BeFalse();

    [Fact]
    public void Defaults_AreValid_AndPageSizeIs20()
    {
        var query = new GetCampaignsQuery();

        query.PageSize.Should().Be(20);
        _sut.Validate(query).IsValid.Should().BeTrue();
    }

    [Fact]
    public void SortBy_OutsideTheWhitelist_IsRejected()
        => _sut.Validate(new GetCampaignsQuery { SortBy = (CampaignSortBy)99 }).IsValid.Should().BeFalse();

    [Fact]
    public void PublicList_RejectsCancelledStatus()
        => _sut.Validate(new GetCampaignsQuery { Status = CampaignStatus.Cancelled }).IsValid.Should().BeFalse();
}

public class GetCampaignsQueryHandlerTests
{
    private readonly DateTime _now = TestData.Start.UtcDateTime;
    private readonly Mock<IReadDbContext> _read = new();
    private readonly GetCampaignsQueryHandler _sut;
    private readonly Guid _health = Guid.NewGuid();

    public GetCampaignsQueryHandlerTests()
    {
        var campaigns = new List<Campaign>
        {
            Make("بئر مياه", "Water Well", 10, _health, raised: 300m),
            Make("مدرسة", "School", 5, Guid.NewGuid(), raised: 100m),
            Make("علاج", "Treatment", 20, _health, raised: 500m),
        };
        _read.Setup(r => r.Campaigns).Returns(campaigns.AsQueryable());
        _sut = new(_read.Object, new InMemoryQueryExecutor(), TestData.NewClock(),
            NoCache.Instance, Microsoft.Extensions.Options.Options.Create(new CacheOptions()));
    }

    private Campaign Make(string ar, string en, int days, Guid category, decimal raised)
    {
        var c = Campaign.Create(ar, en, "", "", 1000m, _now.AddDays(days), category, Guid.NewGuid(), _now);
        if (raised > 0) TestData.Donate(c, raised, _now);
        return c;
    }

    private async Task<PagedList<CampaignListItemDto>> Run(GetCampaignsQuery q) =>
        (await _sut.Handle(q, CancellationToken.None)).Value;

    [Fact]
    public async Task Search_UsesTheRequestLanguage()
    {
        (await Run(new GetCampaignsQuery { Search = "Water" })).Items.Should().ContainSingle();
        (await Run(new GetCampaignsQuery { Search = "Water", Language = "ar" })).Items.Should().BeEmpty();
        (await Run(new GetCampaignsQuery { Search = "بئر", Language = "ar" })).Items.Should().ContainSingle();
    }

    [Fact]
    public async Task CategoryFilter_ReturnsOnlyThatCategory()
        => (await Run(new GetCampaignsQuery { CategoryId = _health })).TotalCount.Should().Be(2);

    [Theory]
    [InlineData(CampaignSortBy.EndDate, SortDirection.Asc, "School")]
    [InlineData(CampaignSortBy.EndDate, SortDirection.Desc, "Treatment")]
    [InlineData(CampaignSortBy.RaisedAmount, SortDirection.Desc, "Treatment")]
    [InlineData(CampaignSortBy.RaisedAmount, SortDirection.Asc, "School")]
    public async Task Sorting_FollowsWhitelistedColumnAndDirection(
        CampaignSortBy by, SortDirection dir, string expectedFirst)
        => (await Run(new GetCampaignsQuery { SortBy = by, Direction = dir })).Items[0].Title.Should().Be(expectedFirst);

    [Fact]
    public async Task Paging_ReturnsRequestedSliceWithTotals()
    {
        var page2 = await Run(new GetCampaignsQuery
        { SortBy = CampaignSortBy.EndDate, Direction = SortDirection.Asc, Page = 2, PageSize = 2 });

        page2.Items.Should().ContainSingle().Which.Title.Should().Be("Treatment");
        (page2.Page, page2.PageSize, page2.TotalCount, page2.TotalPages).Should().Be((2, 2, 3, 2));
    }

    [Fact]
    public async Task PageBeyondTheEnd_ReturnsEmptyItemsButKeepsTotals()
    {
        var page = await Run(new GetCampaignsQuery { Page = 9, PageSize = 20 });

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(3);
    }
}