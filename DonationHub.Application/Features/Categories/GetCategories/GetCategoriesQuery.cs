using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Common.Caching;
using DonationHub.Application.Common.Results;
using MediatR;
using Microsoft.Extensions.Options;

namespace DonationHub.Application.Features.Categories.GetCategories;

public sealed record GetCategoriesQuery : IRequest<Result<IReadOnlyList<CategoryDto>>>;

internal sealed class GetCategoriesQueryHandler(
    IReadDbContext read, IAsyncQueryExecutor query, ICacheService cache, IOptions<CacheOptions> options)
    : IRequestHandler<GetCategoriesQuery, Result<IReadOnlyList<CategoryDto>>>
{
    public Task<Result<IReadOnlyList<CategoryDto>>> Handle(GetCategoriesQuery q, CancellationToken ct) =>
        cache.GetOrCreateResultAsync(
            CacheKeys.CategoriesGroup, CacheKeys.CategoriesList, options.Value.CategoriesPolicy(),
            async token =>
            {
                IReadOnlyList<CategoryDto> items = await query.ToListAsync(
                    read.Categories.OrderBy(c => c.NameEn).Select(CategoryDto.Projection), token);

                return Result<IReadOnlyList<CategoryDto>>.Success(items);
            }, ct);
}