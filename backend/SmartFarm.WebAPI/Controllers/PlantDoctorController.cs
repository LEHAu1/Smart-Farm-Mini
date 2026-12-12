using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SmartFarm.Application.PlantDoctor;
using SmartFarm.Application.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.WebAPI.Security;

namespace SmartFarm.WebAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/plant-doctor")]
[Produces("application/json")]
public sealed class PlantDoctorController(IPlantDoctorService service, IOptions<PlantDoctorReleaseOptions> releaseOptions) : ControllerBase
{
    [HttpGet("profiles")]
    public async Task<IActionResult> Profiles(CancellationToken ct) => TryOwner(out var owner) ? Ok(await service.GetProfilesAsync(owner, ct)) : Unauthorized();

    [HttpPost("profiles")]
    public async Task<IActionResult> CreateProfile([FromBody] CreatePlantProfileRequest request, CancellationToken ct)
    {
        if (!TryOwner(out var owner)) return Unauthorized();
        try { return Ok(await service.CreateProfileAsync(owner, request.Profile, request.DeviceId, ct)); }
        catch (PlantDoctorServiceException e) { return Problem(statusCode: e.StatusCode, title: e.Code, detail: e.Message); }
        catch (ArgumentException e) { return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]> { ["profile"] = [e.Message] })); }
    }

    [HttpDelete("profiles/{profileId:guid}")]
    public async Task<IActionResult> DeleteProfile(Guid profileId, CancellationToken ct) =>
        !TryOwner(out var owner) ? Unauthorized() : await service.DeleteProfileAsync(owner, profileId, ct) ? NoContent() : NotFound();

    [HttpPut("profiles/{profileId:guid}")]
    public async Task<IActionResult> UpdateProfile(Guid profileId, [FromBody] PlantProfileInput request, CancellationToken ct)
    {
        if (!TryOwner(out var owner)) return Unauthorized();
        try { var result = await service.UpdateProfileAsync(owner, profileId, request, ct); return result is null ? NotFound() : Ok(result); }
        catch (ArgumentException e) { return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]> { ["profile"] = [e.Message] })); }
    }

    [HttpPost("profiles/{profileId:guid}/cameras/{cameraId:guid}/snapshots/{snapshotId:guid}/scan")]
    [EnableRateLimiting(PlantDoctorRateLimitPolicy.Name)]
    public async Task<IActionResult> Scan(Guid profileId, Guid cameraId, Guid snapshotId,
        [FromQuery] PlantDoctorScanMode mode = PlantDoctorScanMode.Manual, CancellationToken ct = default)
    {
        if (!TryOwner(out var owner)) return Unauthorized();
        if (!releaseOptions.Value.EnableImageAssessment)
            return DisabledFeature("PLANT_DOCTOR_IMAGE_DISABLED", "Image assessment is disabled in this release configuration.");
        try { return Ok(await service.ScanAsync(owner, profileId, cameraId, snapshotId, mode, ct)); }
        catch (PlantDoctorServiceException e) { return Problem(statusCode: e.StatusCode, title: e.Code, detail: e.Message); }
        catch (InvalidDataException e) { return Problem(statusCode: 422, title: "IMAGE_REJECTED", detail: e.Message); }
        catch (FileNotFoundException) { return NotFound(); }
    }

    [HttpGet("profiles/{profileId:guid}/scans")]
    public async Task<IActionResult> Scans(Guid profileId, CancellationToken ct)
    {
        if (!TryOwner(out var owner)) return Unauthorized();
        try { return Ok(await service.GetScansAsync(owner, profileId, ct)); }
        catch (PlantDoctorServiceException e) { return Problem(statusCode: e.StatusCode, title: e.Code, detail: e.Message); }
    }

    [HttpGet("profiles/{profileId:guid}/alerts")]
    public async Task<IActionResult> Alerts(Guid profileId, CancellationToken ct)
    {
        if (!TryOwner(out var owner)) return Unauthorized();
        try { return Ok(await service.GetAlertsAsync(owner, profileId, ct)); }
        catch (PlantDoctorServiceException e) { return Problem(statusCode: e.StatusCode, title: e.Code, detail: e.Message); }
    }

    [HttpPost("alerts/{alertId:guid}/resolve")]
    public async Task<IActionResult> ResolveAlert(Guid alertId, CancellationToken ct) =>
        !TryOwner(out var owner) ? Unauthorized() : await service.ResolveAlertAsync(owner, alertId, ct) ? NoContent() : NotFound();

    [HttpGet("profiles/{profileId:guid}/chat")]
    public async Task<IActionResult> ChatHistory(Guid profileId, CancellationToken ct)
    {
        if (!TryOwner(out var owner)) return Unauthorized();
        try { return Ok(await service.GetChatAsync(owner, profileId, ct)); }
        catch (PlantDoctorServiceException e) { return Problem(statusCode: e.StatusCode, title: e.Code, detail: e.Message); }
    }

    [HttpPost("profiles/{profileId:guid}/chat")]
    [EnableRateLimiting(PlantDoctorRateLimitPolicy.Name)]
    public async Task<IActionResult> Chat(Guid profileId, [FromBody] PlantChatRequest request, CancellationToken ct)
    {
        if (!TryOwner(out var owner)) return Unauthorized();
        if (!releaseOptions.Value.EnableChat)
            return DisabledFeature("PLANT_DOCTOR_CHAT_DISABLED", "Plant Doctor chat is disabled in this release configuration.");
        try { return Ok(await service.ChatAsync(owner, profileId, request.Message, ct)); }
        catch (PlantDoctorServiceException e) { return Problem(statusCode: e.StatusCode, title: e.Code, detail: e.Message); }
    }

    private bool TryOwner(out Guid ownerId) => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out ownerId) && ownerId != Guid.Empty;

    private ObjectResult DisabledFeature(string code, string detail) => Problem(
        statusCode: StatusCodes.Status503ServiceUnavailable,
        title: code,
        detail: detail);
}

public sealed record CreatePlantProfileRequest([Required] Guid DeviceId, [Required] PlantProfileInput Profile);
public sealed record PlantChatRequest([Required, StringLength(1500, MinimumLength = 1)] string Message);
