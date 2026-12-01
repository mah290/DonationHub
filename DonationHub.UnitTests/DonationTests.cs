using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Behaviors;
using DonationHub.Application.Common.Exceptions;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Application.Features.Donations;
using DonationHub.Application.Features.Donations.CreateDonation;
using DonationHub.Application.Features.Donations.GetDonationById;
using DonationHub.Application.Features.Donations.MarkDonationSucceeded;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Common;
using DonationHub.Domain.Donations;
using DonationHub.Domain.Enums;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace DonationHub.UnitTests;

public class DonationDomainTests
{
    private readonly FakeTimeProvider _clock = TestData.NewClock();
    private DateTime Now => _clock.GetUtcNow().UtcDateTime;
    private readonly DonationOptions _options = new();

    [Theory]
    [InlineData("0.99")]
    [InlineData("0")]
    [InlineData("10000.01")]
    public void Create_AmountOutsideRange_ThrowsAmountOutOfRange(string amount)
    {
        var campaign = TestData.NewCampaign(Now);

        var act = () => Donation.Create(campaign, Guid.NewGuid(), decimal.Parse(amount), _options, Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("Donation.AmountOutOfRange");
    }

    [Theory]
    [InlineData("1.00")]
    [InlineData("10000.00")]
    public void Create_AmountAtBoundaries_StartsPending(string amount)
    {
        var donation = Donation.Create(
            TestData.NewCampaign(Now), Guid.NewGuid(), decimal.Parse(amount), _options, Now);

        donation.Status.Should().Be(DonationStatus.Pending);
    }

    [Fact]
    public void Create_AfterCampaignEndDate_ThrowsNotActive()
    {
        var campaign = TestData.NewCampaign(Now, daysToEnd: 10);
        _clock.Advance(TimeSpan.FromDays(11));

        var act = () => Donation.Create(campaign, Guid.NewGuid(), 25m, _options, Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("Campaign.NotActive");
    }

    [Fact]
    public void Create_OnCancelledCampaign_ThrowsNotActive()
    {
        var campaign = TestData.NewCampaign(Now);
        campaign.Cancel(Now);

        var act = () => Donation.Create(campaign, Guid.NewGuid(), 25m, _options, Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("Campaign.NotActive");
    }

    [Fact]
    public void MarkSucceeded_SetsStateReceiptAndRaisedAmount()
    {
        var campaign = TestData.NewCampaign(Now, goal: 1000m);
        var donation = Donation.Create(campaign, Guid.NewGuid(), 25m, _options, Now);

        donation.MarkSucceeded(campaign, "DN-2026-000042", Now);

        donation.Status.Should().Be(DonationStatus.Succeeded);
        donation.CompletedAt.Should().Be(Now);
        donation.ReceiptNumber.Should().Be("DN-2026-000042");
        campaign.RaisedAmount.Should().Be(25m);
    }

    [Fact]
    public void MarkSucceeded_ReachingGoal_CompletesCampaign()
    {
        var campaign = TestData.NewCampaign(Now, goal: 100m);
        var donation = Donation.Create(campaign, Guid.NewGuid(), 100m, _options, Now);

        donation.MarkSucceeded(campaign, "DN-2026-000001", Now);

        campaign.Status.Should().Be(CampaignStatus.Completed);
    }

    [Fact]
    public void FinalDonation_CannotChange()
    {
        var campaign = TestData.NewCampaign(Now, goal: 1000m);
        var donation = Donation.Create(campaign, Guid.NewGuid(), 25m, _options, Now);
        donation.MarkSucceeded(campaign, "DN-2026-000001", Now);

        var again = () => donation.MarkSucceeded(campaign, "DN-2026-000002", Now);
        var fail = () => donation.MarkFailed("x", Now);

        again.Should().Throw<DomainException>().Which.Code.Should().Be("Donation.InvalidState");
        fail.Should().Throw<DomainException>().Which.Code.Should().Be("Donation.InvalidState");
        campaign.RaisedAmount.Should().Be(25m);   
    }
}

public class CreateDonationCommandHandlerTests
{
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IGenericRepository<Donation>> _donations = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly FakeTimeProvider _clock = TestData.NewClock();
    private readonly CreateDonationCommandHandler _sut;

    public CreateDonationCommandHandlerTests() =>
        _sut = new(_campaigns.Object, _donations.Object, Options.Create(new DonationOptions()),
            _uow.Object, _clock);

    private Campaign ExistingCampaign()
    {
        var campaign = TestData.NewCampaign(_clock.GetUtcNow().UtcDateTime);
        _campaigns.Setup(r => r.GetByIdAsync(campaign.Id, It.IsAny<CancellationToken>())).ReturnsAsync(campaign);
        return campaign;
    }

    private static CreateDonationCommand Command(Guid campaignId, decimal amount) =>
        new() { CampaignId = campaignId, UserId = Guid.NewGuid(), Amount = amount };

    private Task<Result<DonationDto>> ViaPipeline(CreateDonationCommand cmd) =>
        new DomainExceptionBehavior<CreateDonationCommand, Result<DonationDto>>()
            .Handle(cmd, token => _sut.Handle(cmd, token), CancellationToken.None);

    [Fact]
    public async Task Handle_ValidRequest_AddsPendingDonationAndSavesOnce()
    {
        var campaign = ExistingCampaign();
        var cmd = Command(campaign.Id, 25m);

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(DonationStatus.Pending);
        result.Value.Amount.Should().Be(25m);
        result.Value.DonorUserId.Should().Be(cmd.UserId);
        _donations.Verify(r => r.AddAsync(
            It.Is<Donation>(d => d.CampaignId == campaign.Id && d.Amount == 25m),
            It.IsAny<CancellationToken>()), Times.Once);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_UnknownCampaign_ReturnsNotFoundAndNeverSaves()
    {
        var id = Guid.NewGuid();
        _campaigns.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync((Campaign?)null);

        var result = await _sut.Handle(Command(id, 25m), CancellationToken.None);

        result.Error.Code.Should().Be("Campaign.NotFound");
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Pipeline_AmountOutOfRange_Returns422()
    {
        var campaign = ExistingCampaign();

        var result = await ViaPipeline(Command(campaign.Id, 0.5m));

        result.Error.Code.Should().Be("Donation.AmountOutOfRange");
        result.Error.Type.Should().Be(ErrorType.UnprocessableEntity);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Pipeline_InactiveCampaign_Returns409()
    {
        var campaign = ExistingCampaign();
        campaign.Cancel(_clock.GetUtcNow().UtcDateTime);

        var result = await ViaPipeline(Command(campaign.Id, 25m));

        result.Error.Code.Should().Be("Campaign.NotActive");
        result.Error.Type.Should().Be(ErrorType.Conflict);
    }
}

public class GetDonationByIdQueryHandlerTests
{
    private readonly DateTime _now = TestData.Start.UtcDateTime;
    private readonly Mock<IReadDbContext> _read = new();
    private readonly Campaign _campaign;
    private readonly Donation _donation;
    private readonly Guid _owner = Guid.NewGuid();

    public GetDonationByIdQueryHandlerTests()
    {
        _campaign = TestData.NewCampaign(_now);
        _donation = Donation.Create(_campaign, _owner, 25m, new DonationOptions(), _now);

        _read.Setup(r => r.Donations).Returns(new List<Donation> { _donation }.AsQueryable());
        _read.Setup(r => r.CampaignsIncludingDeleted).Returns(new List<Campaign> { _campaign }.AsQueryable());
    }

    private Task<Result<DonationDto>> Get(Guid userId, bool isAdmin, string language = "en") =>
        new GetDonationByIdQueryHandler(_read.Object, new InMemoryQueryExecutor())
            .Handle(new GetDonationByIdQuery(_donation.Id, userId, isAdmin, language), CancellationToken.None);

    [Fact]
    public async Task Owner_GetsOwnDonation_WithCampaignTitleInRequestedLanguage()
    {
        var english = await Get(_owner, isAdmin: false);
        var arabic = await Get(_owner, isAdmin: false, "ar");

        english.Value.CampaignTitle.Should().Be("Campaign");
        arabic.Value.CampaignTitle.Should().Be("حملة");
    }

    [Fact]
    public async Task AnotherUser_Gets404NotFound_NotForbidden()
    {
        var result = await Get(Guid.NewGuid(), isAdmin: false);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Donation.NotFound");
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task Admin_CanGetAnyDonation()
    {
        var result = await Get(Guid.NewGuid(), isAdmin: true);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(_donation.Id);
    }

    [Fact]
    public async Task UnknownId_ReturnsTheSameNotFoundAsSomeoneElsesDonation()
    {
        var unknown = await new GetDonationByIdQueryHandler(_read.Object, new InMemoryQueryExecutor())
            .Handle(new GetDonationByIdQuery(Guid.NewGuid(), _owner, false, "en"), CancellationToken.None);
        var notMine = await Get(Guid.NewGuid(), isAdmin: false);

        unknown.Error.Should().Be(notMine.Error);   
    }
}

public class MarkDonationSucceededCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Donation>> _donations = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IReceiptNumberGenerator> _receipts = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<ILogger<MarkDonationSucceededCommandHandler>> _logger = new();
    private readonly FakeTimeProvider _clock = TestData.NewClock();
    private readonly MarkDonationSucceededCommandHandler _sut;

    public MarkDonationSucceededCommandHandlerTests()
    {
        _receipts.Setup(r => r.NextAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("DN-2026-000042");
        _sut = new(_donations.Object, _campaigns.Object, _receipts.Object, _uow.Object, _clock, _logger.Object);
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private (Donation Donation, Campaign Campaign) PendingDonation(decimal goal = 1000m, decimal amount = 25m)
    {
        var campaign = TestData.NewCampaign(Now, goal);
        var donation = Donation.Create(campaign, Guid.NewGuid(), amount, new DonationOptions(), Now);
        _donations.Setup(r => r.GetByIdAsync(donation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(donation);
        _campaigns.Setup(r => r.GetByIdIncludingDeletedAsync(campaign.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(campaign);
        return (donation, campaign);
    }

    private void VerifyWarnings(Times times) =>
        _logger.Verify(l => l.Log(LogLevel.Warning, It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), times);

    [Fact]
    public async Task Handle_PendingDonation_SucceedsWithReceiptAndUpdatesCampaignInOneSave()
    {
        var (donation, campaign) = PendingDonation();

        var result = await _sut.Handle(new MarkDonationSucceededCommand(donation.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(DonationStatus.Succeeded);
        result.Value.ReceiptNumber.Should().Be("DN-2026-000042");
        result.Value.CompletedAt.Should().Be(Now);
        campaign.RaisedAmount.Should().Be(25m);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        VerifyWarnings(Times.Never());
    }

    [Fact]
    public async Task Handle_GoalReached_CompletesCampaign()
    {
        var (donation, campaign) = PendingDonation(goal: 100m, amount: 100m);

        await _sut.Handle(new MarkDonationSucceededCommand(donation.Id), CancellationToken.None);

        campaign.Status.Should().Be(CampaignStatus.Completed);
    }

    [Fact]
    public async Task Handle_UnknownDonation_ReturnsNotFound()
    {
        _donations.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Donation?)null);

        var result = await _sut.Handle(new MarkDonationSucceededCommand(Guid.NewGuid()), CancellationToken.None);

        result.Error.Code.Should().Be("Donation.NotFound");
    }

    [Fact]
    public async Task Handle_AlreadySucceeded_ReturnsInvalidStateWithoutReceiptOrSave()
    {
        var (donation, campaign) = PendingDonation();
        donation.MarkSucceeded(campaign, "DN-2026-000001", Now);

        var result = await _sut.Handle(new MarkDonationSucceededCommand(donation.Id), CancellationToken.None);

        result.Error.Code.Should().Be("Donation.InvalidState");
        result.Error.Type.Should().Be(ErrorType.Conflict);
        _receipts.Verify(r => r.NextAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_LatePayment_AcceptsMoneyAndLogsWarning()
    {
        var (donation, campaign) = PendingDonation(goal: 1000m, amount: 50m);
        _clock.Advance(TimeSpan.FromDays(11));   

        var result = await _sut.Handle(new MarkDonationSucceededCommand(donation.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(DonationStatus.Succeeded);
        campaign.RaisedAmount.Should().Be(50m);
        VerifyWarnings(Times.Once());
    }

    [Fact]
    public async Task Handle_ConcurrentCampaignUpdate_RetriesWithFreshEntitiesAndSucceeds()
    {
        var (first, firstCampaign) = PendingDonation();
        var (second, secondCampaign) = PendingDonation();   

        _donations.SetupSequence(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(first).ReturnsAsync(second);
        _campaigns.SetupSequence(r => r.GetByIdIncludingDeletedAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(firstCampaign).ReturnsAsync(secondCampaign);
        _uow.SetupSequence(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConcurrencyException())
            .ReturnsAsync(2);

        var result = await _sut.Handle(new MarkDonationSucceededCommand(first.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _uow.Verify(u => u.ClearChanges(), Times.Once);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        _receipts.Verify(r => r.NextAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ConcurrencyKeepsFailing_GivesUpAfterMaxAttempts()
    {
        var (donation, _) = PendingDonation();
        _donations.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => PendingDonation().Donation);
        _uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new ConcurrencyException());

        var act = () => _sut.Handle(new MarkDonationSucceededCommand(donation.Id), CancellationToken.None);

        await act.Should().ThrowAsync<ConcurrencyException>();   
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(5));
    }
}