using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Camera;
using SmartFarm.WebAPI.Controllers;

namespace SmartFarm.UnitTests.Services;

public sealed class CameraUploadControllerTests
{
    [Fact]
    public async Task UploadRequiresAuthenticatedOwnerBeforeInspectingFile()
    {
        var cameras = new Mock<ICameraService>(MockBehavior.Strict);
        var controller = CreateController(cameras.Object, ownerId: null);

        var result = await controller.UploadSnapshot(Guid.NewGuid(), image: null);

        Assert.IsType<UnauthorizedResult>(result);
        cameras.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadUsesMultipartImageFieldAndAuthenticatedOwner()
    {
        var ownerId = Guid.NewGuid();
        var cameraId = Guid.NewGuid();
        var expected = new CameraSnapshotDto(Guid.NewGuid(), cameraId, 64, DateTimeOffset.UtcNow, "SCREEN_CAPTURE");
        var cameras = new Mock<ICameraService>(MockBehavior.Strict);
        cameras.Setup(service => service.UploadSnapshotAsync(cameraId, ownerId, It.IsAny<Stream>(), 64, "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);
        var controller = CreateController(cameras.Object, ownerId);
        var file = new FormFile(new MemoryStream(new byte[64]), 0, 64, "image", "capture.jpg")
        {
            Headers = new HeaderDictionary()
        };
        file.Headers["Content-Type"] = "image/jpeg";

        var result = await controller.UploadSnapshot(cameraId, file);

        Assert.IsType<CreatedAtActionResult>(result);
        cameras.VerifyAll();
    }

    [Fact]
    public async Task UploadMissingImageReturnsStructuredBadRequest()
    {
        var cameras = new Mock<ICameraService>(MockBehavior.Strict);
        var controller = CreateController(cameras.Object, Guid.NewGuid());

        var result = await controller.UploadSnapshot(Guid.NewGuid(), image: null);

        var error = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, error.StatusCode);
        Assert.Contains("CAMERA_IMAGE_REQUIRED", error.Value!.ToString(), StringComparison.Ordinal);
        cameras.VerifyNoOtherCalls();
    }

    private static CamerasController CreateController(ICameraService service, Guid? ownerId)
    {
        var controller = new CamerasController(service);
        var claims = ownerId.HasValue
            ? new[] { new Claim(ClaimTypes.NameIdentifier, ownerId.Value.ToString()) }
            : Array.Empty<Claim>();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
            }
        };
        return controller;
    }
}
