using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.Application.PlantDoctor;
using SmartFarm.WebAPI.Controllers;

namespace SmartFarm.UnitTests.Controllers;

public sealed class PlantDoctorReleaseFallbackTests
{
    [Fact]
    public async Task ImageScanIsRejectedWhenReleaseFlagDefaultsOff()
    {
        var service = new Mock<IPlantDoctorService>(MockBehavior.Strict);
        var controller = Create(service.Object, new PlantDoctorReleaseOptions());

        var result = await controller.Scan(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var problem = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, problem.StatusCode);
        Assert.Equal("PLANT_DOCTOR_IMAGE_DISABLED", Assert.IsType<ProblemDetails>(problem.Value).Title);
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ChatIsRejectedWhenReleaseFlagDefaultsOff()
    {
        var service = new Mock<IPlantDoctorService>(MockBehavior.Strict);
        var controller = Create(service.Object, new PlantDoctorReleaseOptions());

        var result = await controller.Chat(Guid.NewGuid(), new PlantChatRequest("What can be observed?"), CancellationToken.None);

        var problem = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, problem.StatusCode);
        Assert.Equal("PLANT_DOCTOR_CHAT_DISABLED", Assert.IsType<ProblemDetails>(problem.Value).Title);
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ProfileReadsRemainAvailableInSafeFallback()
    {
        var service = new Mock<IPlantDoctorService>();
        service.Setup(x => x.GetProfilesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PlantProfileView>());
        var controller = Create(service.Object, new PlantDoctorReleaseOptions());

        var result = await controller.Profiles(CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        service.Verify(x => x.GetProfilesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static PlantDoctorController Create(IPlantDoctorService service, PlantDoctorReleaseOptions options)
    {
        var controller = new PlantDoctorController(service, Options.Create(options));
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }
}
