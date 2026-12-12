using Asp.Versioning;
using DonationHub.Api.Extensions;
using DonationHub.Api.RateLimiting;
using DonationHub.Application.Features.Donations.CreateDonation;
using DonationHub.Application.Features.Donations.GetDonationById;
using DonationHub.Application.Features.Donations.GetMyDonations;
using DonationHub.Application.Features.Donations.GetRecentDonors;
using DonationHub.Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DonationHub.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
public sealed class DonationsController(IMediator mediator) : ControllerBase
{
    // DON-01
    [HttpPost("campaigns/{campaignId:guid}/donations")]
    [Authorize(Roles = $"{Roles.Donor},{Roles.CampaignManager},{Roles.Admin}")]
    [EnableRateLimiting(RateLimitPolicies.Donations)]
    public async Task<IActionResult> Create(
        Guid campaignId, CreateDonationCommand command, CancellationToken ct)
        => this.ToCreatedAtRoute(
            await mediator.Send(command with { CampaignId = campaignId, UserId = User.GetUserId() }, ct),
            "GetDonationById", d => new { id = d.Id });

    // DON-03
    [HttpGet("donations/mine"), Authorize]
    public async Task<IActionResult> GetMine([FromQuery] GetMyDonationsQuery query, CancellationToken ct)
        => this.ToOk(await mediator.Send(
            query with { UserId = User.GetUserId(), Language = Request.GetLanguage() }, ct));

    // DON-04
    [HttpGet("donations/{id:guid}", Name = "GetDonationById"), Authorize]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
        => this.ToOk(await mediator.Send(
            new GetDonationByIdQuery(id, User.GetUserId(), User.IsInRole(Roles.Admin), Request.GetLanguage()), ct));

    // DON-12: 
    [HttpGet("campaigns/{campaignId:guid}/donations/recent"), AllowAnonymous]
    public async Task<IActionResult> GetRecentDonors(
        Guid campaignId, [FromQuery] int limit = 10, CancellationToken ct = default)
        => this.ToOk(await mediator.Send(new GetRecentDonorsQuery(campaignId, limit), ct));
}