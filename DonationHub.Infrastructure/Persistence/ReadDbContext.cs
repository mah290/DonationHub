using DonationHub.Application.Common.Abstractions;
using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Categories;
using DonationHub.Domain.Donations;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace DonationHub.Infrastructure.Persistence
{
    internal sealed class ReadDbContext(AppDbContext context) : IReadDbContext
    {
        public IQueryable<Category> Categories => context.Categories.AsNoTracking();
        public IQueryable<Campaign> Campaigns => context.Campaigns.AsNoTracking();
        public IQueryable<Donation> Donations => context.Donations.AsNoTracking();

        public IQueryable<Campaign> CampaignsIncludingDeleted => 
            context.Campaigns.IgnoreQueryFilters().AsNoTracking();
        public IQueryable<UserNameRow> DonorNames =>
            context.Users.AsNoTracking().Select(u => new UserNameRow(u.Id, u.FullName));
        public IQueryable<UserContactRow> UserContacts =>
            context.Users.AsNoTracking().Select(u => new UserContactRow(u.Id, u.Email!, u.FullName, u.PreferredLanguage));
    }
}
