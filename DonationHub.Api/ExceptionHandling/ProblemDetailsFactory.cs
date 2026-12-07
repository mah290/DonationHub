using DonationHub.Api.Extensions;
using DonationHub.Application.Common.Results;
using DonationHub.Application.Resources;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace DonationHub.Api.ExceptionHandling;

internal static class ProblemFactory
{
    public static ProblemDetails Create(HttpContext http, Error error)
    {
        var status = error.Type.ToStatusCode();

        ProblemDetails problem = error.ValidationErrors is { Count: > 0 } errors
            ? new ValidationProblemDetails(errors.ToDictionary(e => e.Key, e => e.Value))
            : new ProblemDetails();

        Fill(http, problem, status, Text(http, error.Code, error.Message, error.Args), error.Code);
        return problem;
    }

    public static ProblemDetails Create(
        HttpContext http, int status, string fallbackTitle, string code, IReadOnlyList<object>? args = null)
    {
        var problem = new ProblemDetails();
        Fill(http, problem, status, Text(http, code, fallbackTitle, args), code);
        return problem;
    }

    private static string Text(HttpContext http, string code, string fallback, IReadOnlyList<object>? args)
    {
        var localizer = http.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();
        var text = localizer[code, (args ?? []).ToArray()];

        return text.ResourceNotFound ? fallback : text.Value;
    }

    private static void Fill(HttpContext http, ProblemDetails problem, int status, string title, string code)
    {
        problem.Type = $"https://httpstatuses.io/{status}";
        problem.Title = title;
        problem.Status = status;
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = System.Diagnostics.Activity.Current?.Id ?? http.TraceIdentifier;
    }
}