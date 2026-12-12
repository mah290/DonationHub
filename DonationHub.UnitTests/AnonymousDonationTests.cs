using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Application.Features.Donations.GetRecentDonors;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Donations;
using DonationHub.Domain.Enums;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;

namespace DonationHub.UnitTests;

public class AnonymousDonationTests
{
    private readonly DateTime _now = TestData.Start.UtcDateTime;

    [Fact]
    public void Create_DefaultsToNotAnonymous_AndKeepsTheFlag()
    {
        var campaign = TestData.NewCampaign(_now);

        Donation.Create(campaign, Guid.NewGuid(), 25m, new DonationOptions(), _now).IsAnonymous.Should().BeFalse();
        Donation.Create(campaign, Guid.NewGuid(), 25m, new DonationOptions(), _now, isAnonymous: true)
            .IsAnonymous.Should().BeTrue();
    }
}

public class GetRecentDonorsQueryHandlerTests
{
    private readonly DateTime _now = TestData.Start.UtcDateTime;
    private readonly Mock<IReadDbContext> _read = new();
    private readonly Campaign _campaign;
    private readonly List<Donation> _donations = [];
    private readonly List<UserNameRow> _users = [];

    public GetRecentDonorsQueryHandlerTests()
    {
        _campaign = TestData.NewCampaign(_now, goal: 100_000m);
        _read.Setup(r => r.Campaigns).Returns(new List<Campaign> { _campaign }.AsQueryable());
        _read.Setup(r => r.Donations).Returns(() => _donations.AsQueryable());
        _read.Setup(r => r.DonorNames).Returns(() => _users.AsQueryable());
    }

    private void Donate(string name, decimal amount, bool anonymous, int minutesAgo = 0, bool succeed = true)
    {
        var user = Guid.NewGuid();
        _users.Add(new UserNameRow(user, name));

        var donation = Donation.Create(_campaign, user, amount, new DonationOptions(), _now, anonymous);
        if (succeed) donation.MarkSucceeded(_campaign, _now.AddMinutes(-minutesAgo));
        _donations.Add(donation);
    }

    private Task<DonationHub.Application.Common.Results.Result<IReadOnlyList<RecentDonorDto>>> Run(
        Guid? campaignId = null, int limit = 10) =>
        new GetRecentDonorsQueryHandler(_read.Object, new InMemoryQueryExecutor(), NoCache.Instance,
            Options.Create(new CacheOptions()))
            .Handle(new GetRecentDonorsQuery(campaignId ?? _campaign.Id, limit), CancellationToken.None);

    [Fact]
    public async Task AnonymousDonor_NameIsHidden_OthersAreShown()
    {
        Donate("Ali", 50m, anonymous: false, minutesAgo: 1);
        Donate("Secret Donor", 70m, anonymous: true, minutesAgo: 2);

        var items = (await Run()).Value;

        items.Select(i => i.DonorName).Should().Equal("Ali", null);
        items.Should().OnlyContain(i => i.DonorName != "Secret Donor");
        items[1].IsAnonymous.Should().BeTrue();
        items[1].Amount.Should().Be(70m);   // المبلغ لسه ظاهر
    }

    [Fact]
    public async Task OnlySucceededDonations_AreListed()
    {
        Donate("Paid", 10m, false);
        Donate("Pending", 10m, false, succeed: false);

        (await Run()).Value.Should().ContainSingle().Which.DonorName.Should().Be("Paid");
    }

    [Fact]
    public async Task MostRecentFirst_AndLimited()
    {
        Donate("Old", 10m, false, minutesAgo: 30);
        Donate("New", 10m, false, minutesAgo: 1);
        Donate("Mid", 10m, false, minutesAgo: 10);

        (await Run(limit: 2)).Value.Select(i => i.DonorName).Should().Equal("New", "Mid");
    }

    [Fact]
    public async Task UnknownCampaign_ReturnsNotFound()
        => (await Run(campaignId: Guid.NewGuid())).Error.Code.Should().Be("Campaign.NotFound");

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public void Limit_OutsideRange_IsRejected(int limit)
        => new GetRecentDonorsQueryValidator().Validate(new GetRecentDonorsQuery(Guid.NewGuid(), limit))
            .IsValid.Should().BeFalse();
}

public class CampaignV2MappingTests
{
    [Fact]
    public void V2_NestsProgressAndSchedule_AndDropsInternalFields()
    {
        var end = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);
        var v1 = new CampaignDetailsDto(Guid.NewGuid(), "T", "D", 1000m, 250m, 25m, 19, end, Guid.NewGuid(),
            null, CampaignStatus.Active, Guid.NewGuid(), end, end, [1, 2]);

        var v2 = CampaignDetailsV2Dto.From(v1);

        v2.Progress.Should().Be(new CampaignProgressDto(1000m, 250m, 25m));
        v2.Schedule.Should().Be(new CampaignScheduleDto(end, 19));
        typeof(CampaignDetailsV2Dto).GetProperty("RowVersion").Should().BeNull();
        typeof(CampaignDetailsV2Dto).GetProperty("CreatedByUserId").Should().BeNull();
    }

    [Fact]
    public void Result_Map_KeepsTheErrorOnFailure()
    {
        var failed = DonationHub.Application.Common.Results.Result<int>.Failure(CampaignErrors.NotFound());

        failed.Map(i => i.ToString()).Error.Code.Should().Be("Campaign.NotFound");
    }
}