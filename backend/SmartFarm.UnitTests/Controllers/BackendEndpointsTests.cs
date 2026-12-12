using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Common.Exceptions;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Alert;
using SmartFarm.Application.DTOs.Auth;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Application.DTOs.Device;
using SmartFarm.Application.DTOs.DeviceCommand;
using SmartFarm.Application.DTOs.Irrigation;
using SmartFarm.Domain.Enums;
using SmartFarm.Infrastructure.Persistence.Data;
using SmartFarm.Infrastructure.Mqtt;
using SmartFarm.Application.Services;
using SmartFarm.WebAPI.Controllers;
using SmartFarm.WebAPI.Security;

namespace SmartFarm.UnitTests.Controllers;

public class BackendEndpointsTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _deviceId = Guid.NewGuid();
    private readonly Mock<IAlertService> _alerts = new(MockBehavior.Strict);
    private readonly Mock<IDeviceService> _devices = new(MockBehavior.Strict);
    private readonly Mock<IDeviceCommandService> _commands = new(MockBehavior.Strict);
    private readonly Mock<IAuthService> _auth = new(MockBehavior.Strict);
    private readonly Mock<IIrrigationService> _irrigation = new(MockBehavior.Strict);
    private readonly Mock<IManualIrrigationService> _manualIrrigation = new(MockBehavior.Strict);

    [Fact]
    public async Task GetAlerts_ForwardsOwnerFiltersAndPagination()
    {
        var page = new PageResult<AlertDto>(Array.Empty<AlertDto>(), 0, 2, 10);
        _alerts.Setup(service => service.GetPagedAsync(_userId, _deviceId, "LOW_WATER_LEVEL", AlertSeverity.Critical, false,
                It.Is<PaginationParams>(p => p.PageIndex == 2 && p.PageSize == 10), CancellationToken.None))
            .ReturnsAsync(page);
        var controller = WithUser(new AlertsController(_alerts.Object, _devices.Object));

        var result = await controller.GetAll(AlertSeverity.Critical, false, _deviceId, "LOW_WATER_LEVEL", 2, 10);

        Assert.Same(page, Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("User")]
    public async Task GetAlertSummary_UsesScopeForRole(string role)
    {
        Guid? owner = role == "Admin" ? null : _userId;
        var summary = new AlertSummaryDto(5, 1, 2, 2, 3);
        _alerts.Setup(service => service.GetSummaryAsync(owner, null, null, null, null, CancellationToken.None)).ReturnsAsync(summary);
        var controller = WithUser(new AlertsController(_alerts.Object, _devices.Object), role);

        var result = await controller.GetSummary(cancellationToken: CancellationToken.None);

        Assert.Same(summary, Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    [Fact]
    public async Task GetAlertSummary_ForwardsTheSameFiltersAsTheList()
    {
        var summary = new AlertSummaryDto(2, 1, 1, 0, 1);
        _alerts.Setup(service => service.GetSummaryAsync(_userId, _deviceId, "LOW_WATER_LEVEL",
                AlertSeverity.Critical, false, CancellationToken.None))
            .ReturnsAsync(summary);
        var controller = WithUser(new AlertsController(_alerts.Object, _devices.Object));

        var result = await controller.GetSummary(_deviceId, "LOW_WATER_LEVEL", AlertSeverity.Critical, false,
            CancellationToken.None);

        Assert.Same(summary, Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    [Fact]
    public async Task ResolveAlert_ForAnotherOwner_ReturnsNotFoundWithoutResolving()
    {
        var alert = new AlertDto { Id = Guid.NewGuid(), DeviceId = _deviceId };
        _alerts.Setup(service => service.GetByIdAsync(alert.Id, CancellationToken.None)).ReturnsAsync(alert);
        SetDeviceOwner(Guid.NewGuid());
        var controller = WithUser(new AlertsController(_alerts.Object, _devices.Object));

        var result = await controller.Resolve(alert.Id, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
        _alerts.Verify(service => service.ResolveAlertAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResolveAlert_ReturnsResolvedAlert_AndSkipsRepeatedWrite(bool alreadyResolved)
    {
        var alertId = Guid.NewGuid();
        var alert = new AlertDto { Id = alertId, DeviceId = _deviceId, IsResolved = alreadyResolved };
        var resolved = alreadyResolved ? alert : new AlertDto { Id = alertId, DeviceId = _deviceId, IsResolved = true };
        _alerts.Setup(service => service.GetByIdAsync(alertId, CancellationToken.None)).ReturnsAsync(alert);
        if (!alreadyResolved)
            _alerts.Setup(service => service.ResolveAlertAsync(alertId, CancellationToken.None)).ReturnsAsync(resolved);
        SetDeviceOwner(_userId);
        var controller = WithUser(new AlertsController(_alerts.Object, _devices.Object));

        var result = await controller.Resolve(alertId, CancellationToken.None);

        Assert.Same(resolved, Assert.IsType<OkObjectResult>(result.Result).Value);
        _alerts.Verify(service => service.ResolveAlertAsync(alertId, CancellationToken.None),
            alreadyResolved ? Times.Never() : Times.Once());
    }

    [Fact]
    public async Task CreateCommand_ForOwnedDevice_ReturnsCreatedPendingCommand()
    {
        SetDeviceOwner(_userId);
        var command = new DeviceCommandDto { Id = Guid.NewGuid(), DeviceId = _deviceId, Status = CommandStatus.Pending };
        _commands.Setup(service => service.CreateCommandAsync(
                It.Is<CreateDeviceCommandRequest>(r => r.DeviceId == _deviceId && r.Action == "RESET_SYSTEM" && r.Payload == "{}"),
                CancellationToken.None))
            .ReturnsAsync(command);
        var controller = WithUser(new DeviceCommandsController(_commands.Object, _devices.Object));

        var result = await controller.Create(_deviceId,
            new ManualDeviceCommandRequest { Action = "RESET_SYSTEM", Payload = "{}" }, CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, response.StatusCode);
        Assert.Same(command, response.Value);
    }

    [Fact]
    public async Task CreateCommand_WhenTelemetryOnly_IsRejectedBeforePersistence()
    {
        SetDeviceOwner(_userId);
        var commandRepository = new Mock<IDeviceCommandRepository>(MockBehavior.Strict);
        var deviceRepository = new Mock<IDeviceRepository>(MockBehavior.Strict);
        var commandService = new DeviceCommandService(
            commandRepository.Object,
            deviceRepository.Object,
            new DeviceCommandQueueOptions { CommandCreationEnabled = false },
            NullLogger<DeviceCommandService>.Instance);
        var controller = WithUser(new DeviceCommandsController(commandService, _devices.Object));

        var result = await controller.Create(
            _deviceId,
            new ManualDeviceCommandRequest { Action = "START_PUMP" },
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        Assert.Equal("MANUAL_IRRIGATION_ENDPOINT_REQUIRED", conflict.Value!.GetType().GetProperty("code")!.GetValue(conflict.Value));
        commandRepository.VerifyNoOtherCalls();
        deviceRepository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Commands_ForAnotherOwner_CannotCreateOrRead()
    {
        SetDeviceOwner(Guid.NewGuid());
        var controller = WithUser(new DeviceCommandsController(_commands.Object, _devices.Object));

        var create = await controller.Create(_deviceId,
            new ManualDeviceCommandRequest { Action = "STOP_PUMP" }, CancellationToken.None);
        var history = await controller.GetByDevice(_deviceId, status: null);

        Assert.IsType<NotFoundResult>(create.Result);
        Assert.IsType<NotFoundResult>(history.Result);
        _commands.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("User")]
    public async Task GetCommandHistory_UsesRoleScopeAndStatus(string role)
    {
        Guid? owner = role == "Admin" ? null : _userId;
        var page = new PageResult<DeviceCommandDto>(Array.Empty<DeviceCommandDto>(), 0, 1, 20);
        _commands.Setup(service => service.GetPagedAsync(owner, null, CommandStatus.Failed,
                It.Is<PaginationParams>(p => p.PageIndex == 1 && p.PageSize == 20), CancellationToken.None))
            .ReturnsAsync(page);
        var controller = WithUser(new DeviceCommandsController(_commands.Object, _devices.Object), role);

        var result = await controller.GetAll(CommandStatus.Failed);

        Assert.Same(page, Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    [Fact]
    public async Task UpdateProfile_UsesAuthenticatedUserIdAndReturnsProfile()
    {
        var request = new UpdateProfileRequest { DisplayName = "Smart Farm", PhoneNumber = "0900000000" };
        var profile = new UserProfileDto { Id = _userId, DisplayName = request.DisplayName, PhoneNumber = request.PhoneNumber };
        _auth.Setup(service => service.UpdateProfileAsync(_userId, request, CancellationToken.None)).ReturnsAsync(profile);
        var controller = WithUser(CreateAuthController());

        var result = await controller.UpdateProfile(request, CancellationToken.None);

        Assert.Same(profile, Assert.IsType<OkObjectResult>(result).Value);
    }

    [Fact]
    public async Task ChangePassword_UsesAuthenticatedUserIdAndReturnsNoContent()
    {
        var request = new ChangePasswordRequest
        {
            CurrentPassword = "old-password",
            NewPassword = "new-password",
            ConfirmNewPassword = "new-password"
        };
        _auth.Setup(service => service.ChangePasswordAsync(_userId, request, CancellationToken.None))
            .Returns(Task.CompletedTask);
        var controller = WithUser(CreateAuthController());

        var result = await controller.ChangePassword(request, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task LogoutAll_RevokesSessionsForAuthenticatedUserOnly()
    {
        _auth.Setup(service => service.RevokeAllSessionsAsync(_userId, CancellationToken.None)).ReturnsAsync(3);
        var controller = WithUser(CreateAuthController());

        var result = await controller.LogoutAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(3, ok.Value!.GetType().GetProperty("revokedSessions")!.GetValue(ok.Value));
        _auth.Verify(service => service.RevokeAllSessionsAsync(_userId, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task Register_WhenPublicRegistrationDisabled_ReturnsNotFoundWithoutCreatingAccount()
    {
        var controller = WithUser(CreateAuthController(registrationEnabled: false, environmentName: "Production"));

        var result = await controller.Register(new RegisterRequest(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<NotFoundObjectResult>(result).StatusCode);
        _auth.Verify(service => service.RegisterAsync(It.IsAny<RegisterRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ProfileActions_WithInvalidUserId_DoNotCallAuthService()
    {
        var controller = WithUser(CreateAuthController(), subject: "invalid");

        var update = await controller.UpdateProfile(new UpdateProfileRequest(), CancellationToken.None);
        var change = await controller.ChangePassword(new ChangePasswordRequest(), CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(update);
        Assert.IsType<UnauthorizedResult>(change);
        _auth.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetAlertById_ForOwner_ReturnsAlertDto()
    {
        var alertId = Guid.NewGuid();
        var alert = new AlertDto { Id = alertId, DeviceId = _deviceId, Title = "High Temperature" };
        _alerts.Setup(service => service.GetByIdAsync(alertId, CancellationToken.None)).ReturnsAsync(alert);
        SetDeviceOwner(_userId);
        var controller = WithUser(new AlertsController(_alerts.Object, _devices.Object));

        var result = await controller.GetById(alertId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(alert, ok.Value);
    }

    [Fact]
    public async Task GetAlertById_WhenMissingOrDifferentOwner_ReturnsNotFound()
    {
        var alertId = Guid.NewGuid();
        _alerts.Setup(service => service.GetByIdAsync(alertId, CancellationToken.None)).ReturnsAsync((AlertDto?)null);
        var controller = WithUser(new AlertsController(_alerts.Object, _devices.Object));

        var missing = await controller.GetById(alertId, CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(missing.Result);

        var alert = new AlertDto { Id = alertId, DeviceId = _deviceId };
        _alerts.Setup(service => service.GetByIdAsync(alertId, CancellationToken.None)).ReturnsAsync(alert);
        SetDeviceOwner(Guid.NewGuid());

        var forbiddenOwner = await controller.GetById(alertId, CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(forbiddenOwner.Result);
    }

    [Fact]
    public async Task GetCommandById_ForOwner_ReturnsCommandDto()
    {
        var commandId = Guid.NewGuid();
        var command = new DeviceCommandDto { Id = commandId, DeviceId = _deviceId, Action = "START_PUMP" };
        _commands.Setup(service => service.GetByIdAsync(commandId, CancellationToken.None)).ReturnsAsync(command);
        SetDeviceOwner(_userId);
        var controller = WithUser(new DeviceCommandsController(_commands.Object, _devices.Object));

        var result = await controller.GetById(commandId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(command, ok.Value);
    }

    [Fact]
    public async Task GetCommandById_WhenMissingOrDifferentOwner_ReturnsNotFound()
    {
        var commandId = Guid.NewGuid();
        _commands.Setup(service => service.GetByIdAsync(commandId, CancellationToken.None)).ReturnsAsync((DeviceCommandDto?)null);
        var controller = WithUser(new DeviceCommandsController(_commands.Object, _devices.Object));

        var missing = await controller.GetById(commandId, CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(missing.Result);

        var command = new DeviceCommandDto { Id = commandId, DeviceId = _deviceId };
        _commands.Setup(service => service.GetByIdAsync(commandId, CancellationToken.None)).ReturnsAsync(command);
        SetDeviceOwner(Guid.NewGuid());

        var forbiddenOwner = await controller.GetById(commandId, CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(forbiddenOwner.Result);
    }

    [Fact]
    public async Task GetIrrigationLogById_ForOwner_ReturnsLogDto()
    {
        var logId = Guid.NewGuid();
        var log = new IrrigationLogDto { Id = logId, DeviceId = _deviceId, Mode = IrrigationMode.Automatic };
        _irrigation.Setup(service => service.GetLogByIdAsync(logId, CancellationToken.None)).ReturnsAsync(log);
        SetDeviceOwner(_userId);
        var controller = WithUser(new IrrigationController(_irrigation.Object, _devices.Object, _manualIrrigation.Object));

        var result = await controller.GetLogById(logId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(log, ok.Value);
    }

    [Fact]
    public async Task GetIrrigationLogById_WhenMissingOrForbidden_ReturnsCorrectStatusCode()
    {
        var logId = Guid.NewGuid();
        _irrigation.Setup(service => service.GetLogByIdAsync(logId, CancellationToken.None)).ReturnsAsync((IrrigationLogDto?)null);
        var controller = WithUser(new IrrigationController(_irrigation.Object, _devices.Object, _manualIrrigation.Object));

        var missing = await controller.GetLogById(logId, CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(missing);

        var log = new IrrigationLogDto { Id = logId, DeviceId = _deviceId };
        _irrigation.Setup(service => service.GetLogByIdAsync(logId, CancellationToken.None)).ReturnsAsync(log);
        SetDeviceOwner(Guid.NewGuid());

        var forbiddenResult = await controller.GetLogById(logId, CancellationToken.None);
        var forbiddenObj = Assert.IsType<ObjectResult>(forbiddenResult);
        Assert.Equal(StatusCodes.Status403Forbidden, forbiddenObj.StatusCode);
    }

    [Fact]
    public async Task GetDeviceConnectionStatus_ForOwner_ReturnsConnectionStatusDto()
    {
        var device = new DeviceDto
        {
            Id = _deviceId,
            OwnerId = _userId,
            DeviceCode = "SF-001",
            Name = "Vườn Cà Chua",
            IsOnline = true,
            LastSeenAtUtc = DateTimeOffset.UtcNow
        };
        _devices.Setup(s => s.GetByIdAsync(_deviceId, CancellationToken.None)).ReturnsAsync(device);
        var controller = WithUser(new DevicesController(_devices.Object));

        var result = await controller.GetConnectionStatus(_deviceId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var dto = Assert.IsType<DeviceConnectionStatusDto>(ok.Value);
        Assert.Equal(_deviceId, dto.DeviceId);
        Assert.Equal("SF-001", dto.DeviceCode);
        Assert.Equal("Vườn Cà Chua", dto.Name);
        Assert.True(dto.IsOnline);
        Assert.Equal("Online", dto.ConnectionStatus);
    }

    [Fact]
    public async Task TransferDeviceOwnership_UsesAuthenticatedOwnerAndTargetFromBody()
    {
        var targetOwnerId = Guid.NewGuid();
        var expected = new DeviceDto { Id = _deviceId, OwnerId = targetOwnerId, DeviceCode = "FARM-TRANSFER-TEST" };
        _devices.Setup(service => service.TransferOwnershipAsync(
                _deviceId, _userId, targetOwnerId, CancellationToken.None))
            .ReturnsAsync(expected);
        var controller = WithUser(new DevicesController(_devices.Object), role: "Admin");

        var result = await controller.TransferOwnership(
            _deviceId, new TransferDeviceOwnershipRequest { TargetOwnerId = targetOwnerId }, CancellationToken.None);

        Assert.Same(expected, Assert.IsType<OkObjectResult>(result).Value);
        // Even an Admin claim does not bypass current-owner authorization in the service.
        _devices.Verify(service => service.TransferOwnershipAsync(
            _deviceId, _userId, targetOwnerId, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task TransferDeviceOwnership_WhenServiceDeniesCaller_ReturnsForbidden()
    {
        _devices.Setup(service => service.TransferOwnershipAsync(
                _deviceId, _userId, It.IsAny<Guid>(), CancellationToken.None))
            .ThrowsAsync(new UnauthorizedAccessException());
        var controller = WithUser(new DevicesController(_devices.Object));

        var result = await controller.TransferOwnership(
            _deviceId, new TransferDeviceOwnershipRequest { TargetOwnerId = Guid.NewGuid() }, CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task DeviceAccess_AfterTransfer_DeniesPreviousOwnerAndAllowsNewOwner()
    {
        var newOwnerId = Guid.NewGuid();
        _devices.Setup(service => service.GetByIdAsync(_deviceId, CancellationToken.None))
            .ReturnsAsync(new DeviceDto { Id = _deviceId, OwnerId = newOwnerId, DeviceCode = "FARM-TRANSFER-TEST" });

        var previousOwnerController = WithUser(new DevicesController(_devices.Object));
        var previousOwnerResult = await previousOwnerController.GetById(_deviceId, CancellationToken.None);
        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(previousOwnerResult).StatusCode);

        var newOwnerController = WithUser(new DevicesController(_devices.Object), subject: newOwnerId.ToString());
        var newOwnerResult = await newOwnerController.GetById(_deviceId, CancellationToken.None);
        Assert.Equal(_deviceId, Assert.IsType<DeviceDto>(Assert.IsType<OkObjectResult>(newOwnerResult).Value).Id);
    }

    [Fact]
    public async Task GetDeviceConnectionStatus_WhenMissingOrForbidden_ReturnsCorrectStatusCode()
    {
        _devices.Setup(s => s.GetByIdAsync(_deviceId, CancellationToken.None)).ReturnsAsync((DeviceDto?)null);
        var controller = WithUser(new DevicesController(_devices.Object));

        var missing = await controller.GetConnectionStatus(_deviceId, CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(missing);

        SetDeviceOwner(Guid.NewGuid());
        var forbidden = await controller.GetConnectionStatus(_deviceId, CancellationToken.None);
        var forbiddenObj = Assert.IsType<ObjectResult>(forbidden);
        Assert.Equal(StatusCodes.Status403Forbidden, forbiddenObj.StatusCode);
    }

    [Fact]
    public void Health_Live_ReturnsAliveStatus()
    {
        var options = new DbContextOptionsBuilder<SmartFarmDbContext>()
            .UseSqlServer("Server=dummy;Database=dummy;Connect Timeout=1;")
            .Options;
        var db = new SmartFarmDbContext(options);
        var controller = new HealthController(db, Options.Create(new MqttBrokerSettings()));

        var result = controller.Live();

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
    }

    [Fact]
    public void Health_CheckHealth_ReturnsHealthyStatus()
    {
        var options = new DbContextOptionsBuilder<SmartFarmDbContext>()
            .UseSqlServer("Server=dummy;Database=dummy;Connect Timeout=1;")
            .Options;
        var db = new SmartFarmDbContext(options);
        var controller = new HealthController(db, Options.Create(new MqttBrokerSettings()));

        var result = controller.CheckHealth();

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
    }

    [Fact]
    public async Task Health_Ready_WhenDbUnavailable_ReturnsServiceUnavailable()
    {
        var options = new DbContextOptionsBuilder<SmartFarmDbContext>()
            .UseSqlServer("Server=dummy;Database=dummy;Connect Timeout=1;")
            .Options;
        var db = new SmartFarmDbContext(options);
        var controller = new HealthController(db, Options.Create(new MqttBrokerSettings()));

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var result = await controller.Ready(cts.Token);

        var statusResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, statusResult.StatusCode);
    }

    private void SetDeviceOwner(Guid ownerId)
    {
        _devices.Setup(service => service.GetByIdAsync(_deviceId, CancellationToken.None))
            .ReturnsAsync(new DeviceDto { Id = _deviceId, OwnerId = ownerId });
    }

    private T WithUser<T>(T controller, string role = "User", string? subject = null) where T : ControllerBase
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, subject ?? _userId.ToString()), new Claim(ClaimTypes.Role, role)],
            "Test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    private AuthController CreateAuthController(bool registrationEnabled = true, string environmentName = "Development")
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [AuthRegistrationPolicy.ConfigurationKey] = registrationEnabled.ToString()
            })
            .Build();
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(value => value.EnvironmentName).Returns(environmentName);
        return new AuthController(_auth.Object, configuration, environment.Object);
    }
}
