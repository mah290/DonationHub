//using DonationHub.Application.Common.Results;
//using FluentValidation;
//using MediatR;

//namespace DonationHub.Application.Common.Behaviors;

//internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
//    : IPipelineBehavior<TRequest, TResponse>
//    where TRequest : notnull
//    where TResponse : Result
//{
//    public async Task<TResponse> Handle(
//        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
//    {
//        if (!validators.Any())
//            return await next(ct);

//        var context = new ValidationContext<TRequest>(request);
//        var results = await Task.WhenAll(validators.Select(v => v.ValidateAsync(context, ct)));

//        var failures = results.SelectMany(r => r.Errors).Where(f => f is not null).ToList();
//        if (failures.Count == 0)
//            return await next(ct);


//        var errors = failures
//            .GroupBy(f => ToCamelCase(f.PropertyName))
//            .ToDictionary(
//                g => g.Key,
//                g => g.Select(f => f.ErrorMessage).Distinct().ToArray());

//        return ResultFactory.Failure<TResponse>(CommonErrors.ValidationFailed(errors));
//    }


//    private static string ToCamelCase(string propertyName) =>
//        string.Join('.', propertyName.Split('.').Select(part =>
//            part.Length == 0 ? part : char.ToLowerInvariant(part[0]) + part[1..]));
//}

using System.Globalization;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Resources;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.Extensions.Localization;

namespace DonationHub.Application.Common.Behaviors;

internal sealed class ValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators, IStringLocalizer<SharedResource> localizer)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (!validators.Any())
            return await next(ct);

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(validators.Select(v => v.ValidateAsync(context, ct)));

        var failures = results.SelectMany(r => r.Errors).Where(f => f is not null).ToList();
        if (failures.Count == 0)
            return await next(ct);

        var errors = failures
            .GroupBy(f => ToCamelCase(f.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(Localize).Distinct().ToArray());

        return ResultFactory.Failure<TResponse>(CommonErrors.ValidationFailed(errors));
    }

    private string Localize(ValidationFailure failure)
    {
        var template = localizer[$"Validation.{failure.ErrorCode}"];
        if (template.ResourceNotFound)
            return failure.ErrorMessage;   

        var text = template.Value;
        var values = failure.FormattedMessagePlaceholderValues;

        if (values is not null)
            foreach (var (name, value) in values.Where(kv => kv.Key != "PropertyName"))
                text = text.Replace("{" + name + "}", Convert.ToString(value, CultureInfo.InvariantCulture));

        return text.Replace("{PropertyName}", DisplayName(failure, values));
    }

    private string DisplayName(ValidationFailure failure, IDictionary<string, object>? values)
    {
        var leaf = failure.PropertyName.Split('.')[^1];
        var localized = localizer[$"Property.{leaf}"];

        return localized.ResourceNotFound
            ? values is not null && values.TryGetValue("PropertyName", out var name) ? $"{name}" : leaf
            : localized.Value;
    }

    private static string ToCamelCase(string propertyName) =>
        string.Join('.', propertyName.Split('.').Select(part =>
            part.Length == 0 ? part : char.ToLowerInvariant(part[0]) + part[1..]));
}