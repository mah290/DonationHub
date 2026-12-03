using System.Text.Json.Serialization;
using DonationHub.Application.Common;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Common.Specifications;
using DonationHub.Application.Common.Validation;
using DonationHub.Domain.Enums;
using FluentValidation;
using MediatR;

namespace DonationHub.Application.Features.Campaigns.GetMyCampaigns;

public sealed record GetMyCampaignsQuery : IRequest<Result<PagedList<CampaignAdminDto>>>
{
    [JsonIgnore] public Guid UserId { get; init; }   
    public string? Search { get; init; }             
    public CampaignStatus? Status { get; init; }     
    public CampaignSortBy SortBy { get; init; } = CampaignSortBy.CreatedAt;
    public SortDirection Direction { get; init; } = SortDirection.Desc;
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = Paging.DefaultPageSize;
}

public sealed class GetMyCampaignsQueryValidator : AbstractValidator<GetMyCampaignsQuery>
{
    public GetMyCampaignsQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Status!.Value).IsInEnum().When(x => x.Status is not null);
        RuleFor(x => x.SortBy).IsInEnum();
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.Page).ValidPage();
        RuleFor(x => x.PageSize).ValidPageSize();
    }
}

internal sealed class GetMyCampaignsQueryHandler(IReadDbContext read, IAsyncQueryExecutor query)
    : IRequestHandler<GetMyCampaignsQuery, Result<PagedList<CampaignAdminDto>>>
{
    public async Task<Result<PagedList<CampaignAdminDto>>> Handle(GetMyCampaignsQuery q, CancellationToken ct)
    {
        var spec = CampaignSpecifications.OwnedBy(q.UserId);

        if (q.Status is { } status)
            spec = spec.And(CampaignSpecifications.WithStatus(status));
        if (!string.IsNullOrWhiteSpace(q.Search))
            spec = spec.And(CampaignSpecifications.TitleContains(q.Search.Trim()));

        var rows = CampaignListing.Sort(read.Campaigns.Satisfying(spec), q.SortBy, q.Direction)
            .Select(CampaignAdminDto.Projection);

        return await rows.ToPagedListAsync(query, q.Page, q.PageSize, ct);
    }
}