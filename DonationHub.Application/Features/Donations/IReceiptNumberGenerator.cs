namespace DonationHub.Application.Features.Donations;

public interface IReceiptNumberGenerator
{
    // DN-{year}-{6-digit sequence}
    Task<string> NextAsync(DateTime now, CancellationToken ct = default);
}

public static class ReceiptNumberFormat
{
    public static string Format(int year, int sequence) => $"DN-{year}-{sequence:D6}";
}