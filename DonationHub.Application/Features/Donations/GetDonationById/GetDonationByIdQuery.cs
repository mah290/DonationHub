using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Results;
using DonationHub.Domain.Users;
using FluentValidation;
using MediatR;

namespace DonationHub.Application.Features.Donations.GetDonationById;

public sealed record GetDonationByIdQuery(Guid Id, Guid UserId, bool IsAdmin, string Language)
    : IRequest<Result<DonationDto>>;

public sealed class GetDonationByIdQueryValidator : AbstractValidator<GetDonationByIdQuery>
{
    public GetDonationByIdQueryValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Language).Must(Languages.IsSupported);
    }
}

internal sealed class GetDonationByIdQueryHandler(IReadDbContext read, IAsyncQueryExecutor query)
    : IRequestHandler<GetDonationByIdQuery, Result<DonationDto>>
{
    public async Task<Result<DonationDto>> Handle(GetDonationByIdQuery q, CancellationToken ct)
    {
        var row = await query.FirstOrDefaultAsync(
            DonationReadModel.Project(
                read.Donations.Where(d => d.Id == q.Id),
                read.CampaignsIncludingDeleted,
                q.Language == Languages.Arabic), ct);

        if (row is null || (!q.IsAdmin && row.DonorUserId != q.UserId))
            return DonationErrors.NotFound();

        return row;
    }
}