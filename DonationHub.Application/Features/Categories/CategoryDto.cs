using System.Linq.Expressions;
using DonationHub.Domain.Categories;

namespace DonationHub.Application.Features.Categories;

public sealed record CategoryDto(
    Guid Id,
    string NameAr,
    string NameEn,
    string DescriptionAr,
    string DescriptionEn,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static readonly Expression<Func<Category, CategoryDto>> Projection = c => new CategoryDto(
        c.Id, c.NameAr, c.NameEn, c.DescriptionAr, c.DescriptionEn, c.CreatedAt, c.UpdatedAt);

    private static readonly Func<Category, CategoryDto> Compiled = Projection.Compile();
    public static CategoryDto From(Category category) => Compiled(category);
}
public sealed record CategoryPublicDto(Guid Id, string Name, string Description)
{
    public static Expression<Func<Category, CategoryPublicDto>> Projection(bool arabic) =>
        c => new CategoryPublicDto(
            c.Id,
            arabic ? c.NameAr : c.NameEn,
            arabic ? c.DescriptionAr : c.DescriptionEn);
}
