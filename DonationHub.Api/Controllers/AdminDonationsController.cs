using Asp.Versioning;
using DonationHub.Api.Extensions;
using DonationHub.Application.Features.Donations.GetAdminDonations;
using DonationHub.Application.Features.Donations.MarkDonationSucceeded;
using DonationHub.Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DonationHub.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/donations")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminDonationsController(IMediator mediator) : ControllerBase
{
    // DON-05
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] GetAdminDonationsQuery query, CancellationToken ct)
        => this.ToOk(await mediator.Send(query with { Language = Request.GetLanguage() }, ct));

    // DON-06 (Temporary stub, Sprints 3–4)
    [HttpPost("{id:guid}/mark-succeeded")]
    public async Task<IActionResult> MarkSucceeded(Guid id, CancellationToken ct)
        => this.ToOk(await mediator.Send(new MarkDonationSucceededCommand(id), ct));
}