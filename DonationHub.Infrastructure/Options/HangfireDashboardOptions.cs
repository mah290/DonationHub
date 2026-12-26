using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace DonationHub.Infrastructure.Options
{
    public sealed class HangfireDashboardOptions
    {
        public const string SectionName = "HangfireDashboard";
        [Required , MinLength(3)]
        public string UserName { get; set; } = string.Empty;
        [Required, MinLength(12, ErrorMessage = "Password must be at least 12 characters long.")]
        public string Password { get; set; } = string.Empty;
        [Range(1,64)]
        public int WorkerCount { get; set; } = 4;
        [Range(3,10)]
        public int RetryAttempts { get; set; } = 3;
    }
}
