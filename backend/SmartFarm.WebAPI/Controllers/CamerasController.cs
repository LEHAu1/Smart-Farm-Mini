using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Camera;
using SmartFarm.Application.DTOs.Common;

namespace SmartFarm.WebAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/cameras")]
[Produces("application/json")]
public sealed class CamerasController(ICameraService cameras) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PageResult<CameraDto>>> GetAll(
        [FromQuery, Range(1, int.MaxValue)] int pageNumber = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        return Ok(await cameras.GetPagedAsync(ownerId, pageNumber, pageSize, cancellationToken));
    }

    [HttpGet("providers")]
    public ActionResult<IReadOnlyList<CameraProviderDto>> GetProviders() => Ok(cameras.GetProviders());

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CameraDto>> Get(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        var result = await cameras.GetAsync(id, ownerId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CameraCreateRequest request, CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        try
        {
            var result = await cameras.CreateAsync(ownerId, request, cancellationToken);
            return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
        }
        catch (CameraServiceException exception) { return Error(exception); }
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] CameraUpdateRequest request, CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        try
        {
            var result = await cameras.UpdateAsync(id, ownerId, request, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (CameraServiceException exception) { return Error(exception); }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        return await cameras.DeleteAsync(id, ownerId, cancellationToken) ? NoContent() : NotFound();
    }

    [HttpGet("{id:guid}/status")]
    public async Task<IActionResult> GetStatus(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        try
        {
            var result = await cameras.CheckStatusAsync(id, ownerId, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (CameraServiceException exception) { return Error(exception); }
    }

    [HttpGet("{id:guid}/stream")]
    [Produces("multipart/x-mixed-replace", "video/x-motion-jpeg")]
    public async Task<IActionResult> Stream(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        CameraStreamLease? lease;
        try { lease = await cameras.OpenStreamAsync(id, ownerId, cancellationToken); }
        catch (CameraServiceException exception) { return Error(exception); }
        if (lease is null) return NotFound();

        await using (lease.Lifetime)
        using (var linked = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted, lease.MaximumDurationToken, cancellationToken))
        {
            Response.StatusCode = StatusCodes.Status200OK;
            Response.ContentType = lease.ContentType;
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers.Pragma = "no-cache";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            var buffer = new byte[32 * 1024];
            long copied = 0;
            const long maxStreamBytes = 67_108_864;
            try
            {
                while (true)
                {
                    var count = await lease.Content.ReadAsync(buffer, linked.Token);
                    if (count == 0) break;
                    copied += count;
                    if (copied > maxStreamBytes) break;
                    await Response.Body.WriteAsync(buffer.AsMemory(0, count), linked.Token);
                    await Response.Body.FlushAsync(linked.Token);
                }
            }
            catch (OperationCanceledException) when (linked.IsCancellationRequested) { }
            catch (IOException) when (HttpContext.RequestAborted.IsCancellationRequested) { }
            return new EmptyResult();
        }
    }

    [HttpPost("{id:guid}/snapshots")]
    public async Task<IActionResult> Capture(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        try
        {
            var result = await cameras.CaptureSnapshotAsync(id, ownerId, cancellationToken);
            return result is null ? NotFound() : CreatedAtAction(nameof(GetSnapshot), new { id, snapshotId = result.Id }, result);
        }
        catch (CameraServiceException exception) { return Error(exception); }
    }

    [HttpPost("{id:guid}/snapshots/upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5_500_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5_500_000, ValueLengthLimit = 1024)]
    public async Task<IActionResult> UploadSnapshot(Guid id, [FromForm(Name = "image")] IFormFile? image,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        if (image is null || image.Length <= 0)
            return Error(new CameraServiceException("CAMERA_IMAGE_REQUIRED", "Multipart field 'image' is required.", 400));
        try
        {
            await using var stream = image.OpenReadStream();
            var result = await cameras.UploadSnapshotAsync(id, ownerId, stream, image.Length, image.ContentType, cancellationToken);
            return result is null ? NotFound() : CreatedAtAction(nameof(GetSnapshot), new { id, snapshotId = result.Id }, result);
        }
        catch (CameraServiceException exception) { return Error(exception); }
    }

    [HttpGet("{id:guid}/snapshots")]
    public async Task<ActionResult<PageResult<CameraSnapshotDto>>> GetSnapshots(
        Guid id,
        [FromQuery, Range(1, int.MaxValue)] int pageNumber = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        var result = await cameras.GetSnapshotsAsync(id, ownerId, pageNumber, pageSize, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{id:guid}/snapshots/{snapshotId:guid}")]
    [Produces("image/jpeg")]
    public async Task<IActionResult> GetSnapshot(Guid id, Guid snapshotId, CancellationToken cancellationToken = default)
    {
        if (!TryGetOwner(out var ownerId)) return Unauthorized();
        var result = await cameras.GetSnapshotAsync(id, snapshotId, ownerId, cancellationToken);
        if (result is null) return NotFound();
        try
        {
            var stream = await cameras.OpenSnapshotAsync(result.Value.StorageFileName, cancellationToken);
            Response.Headers.CacheControl = "private, no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(stream, "image/jpeg");
        }
        catch (FileNotFoundException) { return NotFound(); }
    }

    private bool TryGetOwner(out Guid ownerId) => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out ownerId) && ownerId != Guid.Empty;

    private ObjectResult Error(CameraServiceException exception) =>
        StatusCode(exception.StatusCode, new { status = exception.StatusCode, error = exception.Message, code = exception.Code });
}
