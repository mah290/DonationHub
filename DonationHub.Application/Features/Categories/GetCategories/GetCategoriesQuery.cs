using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Common.Validation;
using DonationHub.Domain.Users;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;

namespace DonationHub.Application.Features.Categories.GetCategories;

public sealed record GetCategoriesQuery(string Language) : IRequest<Result<IReadOnlyList<CategoryPublicDto>>>;

public sealed class GetCategoriesQueryValidator : AbstractValidator<GetCategoriesQuery>
{
    public GetCategoriesQueryValidator() => RuleFor(x => x.Language).MustBeSupportedLanguage();
}

internal sealed class GetCategoriesQueryHandler(
    IReadDbContext read, IAsyncQueryExecutor query, ICacheService cache, IOptions<CacheOptions> options)
    : IRequestHandler<GetCategoriesQuery, Result<IReadOnlyList<CategoryPublicDto>>>
{
    public Task<Result<IReadOnlyList<CategoryPublicDto>>> Handle(GetCategoriesQuery q, CancellationToken ct)
    {
        var arabic = q.Language == Languages.Arabic;

        return cache.GetOrCreateResultAsync(
            CacheKeys.CategoriesGroup, CacheKeys.CategoriesList(q.Language), options.Value.CategoriesPolicy(),
            async token =>
            {
                var ordered = arabic
                    ? read.Categories.OrderBy(c => c.NameAr)
                    : read.Categories.OrderBy(c => c.NameEn);

                IReadOnlyList<CategoryPublicDto> items =
                    await query.ToListAsync(ordered.Select(CategoryPublicDto.Projection(arabic)), token);

                return Result<IReadOnlyList<CategoryPublicDto>>.Success(items);
            }, ct);
    }
}