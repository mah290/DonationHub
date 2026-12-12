using Asp.Versioning;
using DonationHub.Api.Extensions;
using DonationHub.Application.Features.Campaigns;
using DonationHub.Application.Features.Campaigns.GetCampaignById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DonationHub.Api.Controllers;

[ApiController]
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/campaigns")]
public sealed class CampaignsV2Controller(IMediator mediator) : ControllerBase
{
    [HttpGet("{id:guid}"), AllowAnonymous]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetCampaignByIdQuery(id, Request.GetLanguage()), ct);
        return this.ToOk(result.Map(CampaignDetailsV2Dto.From));
    }
}