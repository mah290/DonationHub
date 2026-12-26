using Asp.Versioning;
using DonationHub.Api.Authorization;
using DonationHub.Api.Cors;
using DonationHub.Api.ExceptionHandling;
using DonationHub.Api.Hangfire;
using DonationHub.Api.OpenApi;
using DonationHub.Api.RateLimiting;
using DonationHub.Application;
using DonationHub.Application.Common.Abstractions;
using DonationHub.Application.Resources;
using DonationHub.Infrastructure;
using DonationHub.Infrastructure.Jobs;
using DonationHub.Infrastructure.Options;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

//jwt configuration
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;

        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
        bearer.Events = new JwtBearerEvents
        {
            OnChallenge = ctx =>
            {
                ctx.HandleResponse();   // Suppress the default 401 response
                return AuthProblemWriter.WriteAsync(ctx.HttpContext,
                    StatusCodes.Status401Unauthorized,
                    "Authentication is required to access this resource.", "Auth.Unauthorized");
            },
            OnForbidden = ctx => AuthProblemWriter.WriteAsync(ctx.HttpContext,
                StatusCodes.Status403Forbidden,
                "You do not have permission to access this resource.", "Auth.Forbidden")
        };
    });

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

// convert enums to strings in JSON responses (instead of numbers)
builder.Services.AddControllers() 
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IAuthorizationHandler, CampaignOwnershipHandler>();
builder.Services.AddScoped<ICampaignAuthorizer, CampaignAuthorizer>();

builder.Services.AddAuthorization();

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Type = $"https://httpstatuses.io/{ctx.ProblemDetails.Status}";
        ctx.ProblemDetails.Extensions["traceId"] =
            System.Diagnostics.Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;

        if (ctx.ProblemDetails.Extensions.ContainsKey("code")) return;

        ctx.ProblemDetails.Extensions["code"] = "Common.BadRequest";
        if (ctx.ProblemDetails.Status == StatusCodes.Status400BadRequest)
            ctx.ProblemDetails.Title = ctx.HttpContext.RequestServices
                .GetRequiredService<IStringLocalizer<SharedResource>>()["Common.BadRequest"];
    };
});
builder.Services.AddExceptionHandler<AppExceptionHandler>();

builder.Services.AddLocalization();

//// Add services to the container.

//builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
string[] apiVersions = ["v1", "v2"];

builder.Services
    .AddApiVersioning(o =>
    {
        o.DefaultApiVersion = new ApiVersion(1, 0);
        o.ApiVersionReader = new UrlSegmentApiVersionReader();   
        o.ReportApiVersions = true;                              
    })
    .AddMvc()
    .AddApiExplorer(o =>
    {
        o.GroupNameFormat = "'v'V";           
        o.SubstituteApiVersionInUrl = true;   
    });

foreach (var version in apiVersions)
    builder.Services.AddOpenApi(version, o => o.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

builder.Services.AddDonationHubRateLimiting();
builder.Services.AddDonationHubCors();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

builder.Services.AddBackgroundJobs();

var app = builder.Build();

string[] cultures = ["en", "ar"];
app.UseRequestLocalization(o =>
{
    o.SetDefaultCulture("en")
     .AddSupportedCultures(cultures)
     .AddSupportedUICultures(cultures);

    o.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
    o.ApplyCurrentCultureToResponseHeaders = true;   
});

app.UseExceptionHandler();
app.UseStatusCodePages();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        foreach (var version in apiVersions)
            options.AddDocument(version, $"DonationHub {version}", isDefault: version == apiVersions[0]);
    });
}

app.UseHttpsRedirection();
app.UseCors(CorsExtensions.PolicyName);

app.UseMiddleware<DashboardBasicAuthMiddleware>();

app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new DashboardAuthorizationFilter()],
    DashboardTitle = "DonationHub Jobs",
    IsReadOnlyFunc = _ => !app.Environment.IsDevelopment(),
    DisplayStorageConnectionString = false
});

app.UseAuthentication();
app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();

app.Run();
