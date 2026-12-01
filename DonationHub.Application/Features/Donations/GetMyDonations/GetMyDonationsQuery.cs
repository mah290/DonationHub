using System.Text.Json.Serialization;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Results;
using DonationHub.Domain.Users;
using FluentValidation;
using MediatR;

namespace DonationHub.Application.Features.Donations.GetMyDonations;

public sealed record GetMyDonationsQuery : IRequest<Result<PagedResult<DonationDto>>>
{
    [JsonIgnore] public Guid UserId { get; init; }
    [JsonIgnore] public string Language { get; init; } = Languages.English;
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed class GetMyDonationsQueryValidator : AbstractValidator<GetMyDonationsQuery>
{
    public GetMyDonationsQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Language).Must(Languages.IsSupported);
    }
}

internal sealed class GetMyDonationsQueryHandler(IReadDbContext read, IAsyncQueryExecutor query)
    : IRequestHandler<GetMyDonationsQuery, Result<PagedResult<DonationDto>>>
{
    public async Task<Result<PagedResult<DonationDto>>> Handle(GetMyDonationsQuery q, CancellationToken ct)
    {
        var mine = read.Donations.Where(d => d.DonorUserId == q.UserId);   

        var total = await query.CountAsync(mine, ct);
        var items = await query.ToListAsync(
            DonationReadModel.Project(mine, read.CampaignsIncludingDeleted, q.Language == Languages.Arabic)
                .Skip((q.Page - 1) * q.PageSize)
                .Take(q.PageSize), ct);

        return new PagedResult<DonationDto>(items, q.Page, q.PageSize, total);
    }
}