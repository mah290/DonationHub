using DonationHub.Application.Common.Results;
using System.Globalization;

namespace DonationHub.Application.Features.Donations;

public static class DonationErrors
{
    public static Error NotFound() =>
        new("Donation.NotFound", "Donation was not found.", ErrorType.NotFound);

    //public static Error AmountOutOfRange(decimal min, decimal max) =>
    //    new("Donation.AmountOutOfRange",
    //        $"Amount must be between {min} and {max}.", ErrorType.UnprocessableEntity);

    public static Error AmountOutOfRange(decimal min, decimal max) =>
    AmountOutOfRange(
        $"Amount must be between {min} and {max}.",
        [min.ToString("0.##", CultureInfo.InvariantCulture), max.ToString("0.##", CultureInfo.InvariantCulture)]);

    public static Error AmountOutOfRange(string message, IReadOnlyList<object> args) =>
        new("Donation.AmountOutOfRange", message, ErrorType.UnprocessableEntity, null, args);

    public static Error InvalidState() =>
        new("Donation.InvalidState", "Donation is already in a final state.", ErrorType.Conflict);
}