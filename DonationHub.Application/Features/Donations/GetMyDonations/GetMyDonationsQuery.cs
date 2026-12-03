using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Common.Validation;
using DonationHub.Domain.Donations;
using DonationHub.Domain.Enums;
using DonationHub.Domain.Users;
using FluentValidation;
using MediatR;
using System.Text.Json.Serialization;

namespace DonationHub.Application.Features.Donations.GetMyDonations;

public sealed record GetMyDonationsQuery : IRequest<Result<PagedList<DonationDto>>>
{
    [JsonIgnore] public Guid UserId { get; init; }
    [JsonIgnore] public string Language { get; init; } = Languages.English;
    public DonationStatus? Status { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = Paging.DefaultPageSize;
}

public sealed class GetMyDonationsQueryValidator : AbstractValidator<GetMyDonationsQuery>
{
    public GetMyDonationsQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Language).Must(Languages.IsSupported);
        RuleFor(x => x.Status!.Value).IsInEnum().When(x => x.Status is not null);
        RuleFor(x => x.Page).ValidPage();
        RuleFor(x => x.PageSize).ValidPageSize();
    }
}

internal sealed class GetMyDonationsQueryHandler(IReadDbContext read, IAsyncQueryExecutor query)
    : IRequestHandler<GetMyDonationsQuery, Result<PagedList<DonationDto>>>
{
    public async Task<Result<PagedList<DonationDto>>> Handle(GetMyDonationsQuery q, CancellationToken ct)
    {
        IQueryable<Donation> mine = read.Donations.Where(d => d.DonorUserId == q.UserId);   
        if (q.Status is { } status) mine = mine.Where(d => d.Status == status);

        var total = await query.CountAsync(mine, ct);
        if (total == 0) return new PagedList<DonationDto>([], q.Page, q.PageSize, 0);

        var items = await query.ToListAsync(
            DonationReadModel.Project(mine, read.CampaignsIncludingDeleted, q.Language == Languages.Arabic)
                .Skip((q.Page - 1) * q.PageSize)
                .Take(q.PageSize), ct);

        return new PagedList<DonationDto>(items, q.Page, q.PageSize, total);
    }
}