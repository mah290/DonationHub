using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Common.Validation;
using DonationHub.Domain.Users;
using FluentValidation;
using MediatR;

namespace DonationHub.Application.Features.Categories.GetCategoryById;

public sealed record GetCategoryByIdQuery(Guid Id, string Language) : IRequest<Result<CategoryPublicDto>>;

public sealed class GetCategoryByIdQueryValidator : AbstractValidator<GetCategoryByIdQuery>
{
    public GetCategoryByIdQueryValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Language).MustBeSupportedLanguage();
    }
}

internal sealed class GetCategoryByIdQueryHandler(IReadDbContext read, IAsyncQueryExecutor query)
    : IRequestHandler<GetCategoryByIdQuery, Result<CategoryPublicDto>>
{
    public async Task<Result<CategoryPublicDto>> Handle(GetCategoryByIdQuery q, CancellationToken ct)
    {
        var dto = await query.FirstOrDefaultAsync(
            read.Categories.Where(c => c.Id == q.Id)
                .Select(CategoryPublicDto.Projection(q.Language == Languages.Arabic)), ct);

        if (dto is null) return CategoryErrors.NotFound();

        return dto;
    }
}