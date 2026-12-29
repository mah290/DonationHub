using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Categories;
using DonationHub.Domain.Donations;
using System;
using System.Collections.Generic;
using System.Text;

namespace DonationHub.Application.Common.Abstractions
{
    public interface IReadDbContext
    {
        IQueryable<Category> Categories { get; }
        IQueryable<Campaign> Campaigns { get; }
        IQueryable<Donation> Donations { get; }
        IQueryable<Campaign> CampaignsIncludingDeleted { get; }
        IQueryable<UserNameRow> DonorNames { get; }
        IQueryable<UserContactRow> UserContacts { get; }
    }
    public sealed record UserNameRow(Guid Id, string FullName);
    public sealed record UserContactRow(Guid Id, string Email, string FullName, string PreferredLanguage);
}
