using DonationHub.Domain.Campaigns;
using DonationHub.Domain.Common;
using DonationHub.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Text;

namespace DonationHub.Domain.Donations
{
    public sealed class Donation : Entity
    {
        public Guid CampaignId { get; private set; }
        public Guid DonorUserId { get; private set; }
        public decimal Amount { get; private set; }
        public DonationStatus Status { get; private set; }
        public DateTime CreatedAt { get; private set; }
        public DateTime? CompletedAt { get; private set; }
        public string? FailureReason { get; private set; }
        public string? ReceiptNumber { get; private set; }
        public string? ReceiptFileName { get; private set; }
        public bool IsAnonymous { get; private set; }
        private Donation() { }

        public static Donation Create(
            Campaign campaign, Guid donorUserId, decimal amount, DonationOptions options, DateTime now, bool isAnonymous = false)
        {
            campaign.EnsureCanAcceptDonation(now);   // Invariant #3


            //if (amount < options.MinAmount || amount > options.MaxAmount)
            //    throw new DomainException("Donation.AmountOutOfRange",
            //        $"Amount must be between {options.MinAmount} and {options.MaxAmount}.");
            //if (Math.Round(amount, 2) != amount)
            //    throw new DomainException("Donation.AmountOutOfRange",
            //        "Amount cannot have more than 2 decimal places.");
            if (amount < options.MinAmount || amount > options.MaxAmount || Math.Round(amount, 2) != amount)
                throw new DomainException("Donation.AmountOutOfRange",
                    $"Amount must be between {options.MinAmount} and {options.MaxAmount}, with at most two decimal places.",
                    options.MinAmount.ToString("0.##", CultureInfo.InvariantCulture),
                    options.MaxAmount.ToString("0.##", CultureInfo.InvariantCulture));

            return new Donation
            {
                Id = Guid.NewGuid(),
                CampaignId = campaign.Id,
                DonorUserId = donorUserId,
                Amount = amount,
                Status = DonationStatus.Pending,
                CreatedAt = now,
                IsAnonymous = isAnonymous

            };
        }
        public void MarkSucceeded(Campaign campaign, string receiptNumber, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(receiptNumber))
                throw new DomainException("Donation.ReceiptRequired", "Receipt number is required.");

            MarkSucceeded(campaign, now);   
            ReceiptNumber = receiptNumber;
        }

        // Invariants #5, #6, #8
        public void MarkSucceeded(Campaign campaign, DateTime now)
        {
            EnsurePending();

            if (campaign.Id != CampaignId)
                throw new DomainException("donation.campaign_mismatch",
                    "Donation does not belong to this campaign.");

            Status = DonationStatus.Succeeded;
            CompletedAt = now;
            campaign.RegisterSucceededDonation(Amount, now);
            Raise(new DonationSucceededEvent(Id, CampaignId, now));
        }

        // Invariant #8
        public void MarkFailed(string reason, DateTime now)
        {
            EnsurePending();

            Status = DonationStatus.Failed;
            FailureReason = reason;
            CompletedAt = now;
        }

        public void AttachReceipt(string receiptNumber, string receiptFileName)
        {
            if (Status != DonationStatus.Succeeded)
                throw new DomainException("donation.receipt_requires_success",
                    "Receipt is only available for succeeded donations.");

            ReceiptNumber = receiptNumber;
            ReceiptFileName = receiptFileName;
        }
        private void EnsurePending()
        {
            if (Status != DonationStatus.Pending)
                throw new DomainException("Donation.InvalidState",
                    "A succeeded or failed donation cannot change.");
        }

    }
}
