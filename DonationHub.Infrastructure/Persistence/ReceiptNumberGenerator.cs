using DonationHub.Application.Features.Donations;
using Microsoft.EntityFrameworkCore;

namespace DonationHub.Infrastructure.Persistence;

internal sealed class ReceiptNumberGenerator(AppDbContext context) : IReceiptNumberGenerator
{
    public async Task<string> NextAsync(DateTime now, CancellationToken ct = default)
    {
        var next = await context.Database
            .SqlQuery<int>($"SELECT NEXT VALUE FOR [ReceiptNumbers] AS [Value]")
            .SingleAsync(ct);

        return ReceiptNumberFormat.Format(now.Year, next);
    }
}