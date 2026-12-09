using Asp.Versioning;
using DonationHub.Api.Extensions;
using DonationHub.Application.Features.Campaigns.CancelCampaign;
using DonationHub.Application.Features.Campaigns.CreateCampaign;
using DonationHub.Application.Features.Campaigns.DeleteCampaign;
using DonationHub.Application.Features.Campaigns.GetCampaignById;
using DonationHub.Application.Features.Campaigns.GetCampaigns;
using DonationHub.Application.Features.Campaigns.GetMyCampaigns;
using DonationHub.Application.Features.Campaigns.GetSuccessStories;
using DonationHub.Application.Features.Campaigns.UpdateCampaign;
using DonationHub.Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DonationHub.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/campaigns")]
public sealed class CampaignsController(IMediator mediator) : ControllerBase
{

    //[HttpGet, AllowAnonymous]
    //public async Task<IActionResult> GetAll([FromQuery] Guid? categoryId, CancellationToken ct)
    //=> this.ToOk(await mediator.Send(new GetCampaignsQuery(Request.GetLanguage(), categoryId), ct));

    //[HttpGet("success-stories"), AllowAnonymous]
    //public async Task<IActionResult> GetSuccessStories(CancellationToken ct)
    //    => this.ToOk(await mediator.Send(new GetSuccessStoriesQuery(Request.GetLanguage()), ct));

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> GetAll([FromQuery] GetCampaignsQuery query, CancellationToken ct)
    => this.ToOk(await mediator.Send(query with { Language = Request.GetLanguage() }, ct));

    [HttpGet("success-stories"), AllowAnonymous]
    public async Task<IActionResult> GetSuccessStories([FromQuery] GetSuccessStoriesQuery query, CancellationToken ct)
        => this.ToOk(await mediator.Send(query with { Language = Request.GetLanguage() }, ct));

    [HttpGet("{id:guid}", Name = "GetCampaignById"), AllowAnonymous]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
        => this.ToOk(await mediator.Send(new GetCampaignByIdQuery(id, Request.GetLanguage()), ct));

    [HttpPost, Authorize(Roles = Roles.AdminOrManager)]
    public async Task<IActionResult> Create(CreateCampaignCommand command, CancellationToken ct)
    => this.ToCreatedAtRoute(
        await mediator.Send(command with { UserId = User.GetUserId() }, ct),
        "GetCampaignById", c => new { id = c.Id });


    [HttpPut("{id:guid}"), Authorize(Roles = Roles.AdminOrManager)]
    public async Task<IActionResult> Update(Guid id, UpdateCampaignCommand command, CancellationToken ct)
    => this.ToOk(await mediator.Send(command with { Id = id }, ct));

    [HttpDelete("{id:guid}"), Authorize(Roles = Roles.AdminOrManager)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
        => this.ToNoContent(await mediator.Send(new DeleteCampaignCommand(id), ct));

    [HttpPost("{id:guid}/cancel"), Authorize(Roles = Roles.AdminOrManager)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
        => this.ToOk(await mediator.Send(new CancelCampaignCommand(id), ct));


    [HttpGet("mine"), Authorize(Roles = Roles.CampaignManager)]
    public async Task<IActionResult> GetMine([FromQuery] GetMyCampaignsQuery query, CancellationToken ct)
    => this.ToOk(await mediator.Send(query with { UserId = User.GetUserId() }, ct));
}