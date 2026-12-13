using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Common.Exceptions;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.DeviceCommand;
using SmartFarm.Application.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.UnitTests.Services;

public sealed class DeviceCommandDispatchTests
{
    [Fact]
    public async Task CreateCommandAsync_PersistsPendingCommandWithoutPublishing()
    {
        var device = CreateOnlineDevice();
        var commands = new Mock<IDeviceCommandRepository>();
        var devices = new Mock<IDeviceRepository>();
        DeviceCommand? stored = null;

        devices.Setup(repository => repository.GetByIdAsync(device.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(device);
        commands.Setup(repository => repository.AddAsync(It.IsAny<DeviceCommand>(), It.IsAny<CancellationToken>()))
            .Callback<DeviceCommand, CancellationToken>((command, _) => stored = command)
            .Returns(Task.CompletedTask);

        var service = new DeviceCommandService(commands.Object, devices.Object,
            new DeviceCommandQueueOptions { CommandCreationEnabled = true, PendingCommandExpiryMinutes = 10 },
            NullLogger<DeviceCommandService>.Instance);

        var result = await service.CreateCommandAsync(new CreateDeviceCommandRequest
        {
            DeviceId = device.Id,
            Action = "START_PUMP",
            Payload = "{\"durationSeconds\":10}"
        });

        Assert.Equal("START_PUMP", result.Action);
        Assert.Equal("Pending", result.StatusName);
        Assert.Equal(result.Id, stored?.Id);
        Assert.Equal(SmartFarm.Domain.Enums.CommandStatus.Pending, stored?.Status);
        Assert.True(result.ExpiresAtUtc > result.CreatedAtUtc);
        commands.Verify(repository => repository.AddAsync(It.IsAny<DeviceCommand>(), It.IsAny<CancellationToken>()), Times.Once);
        commands.Verify(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateCommandAsync_RejectsUnknownActionBeforePersistence()
    {
        var commands = new Mock<IDeviceCommandRepository>();
        var service = new DeviceCommandService(commands.Object,
            Mock.Of<IDeviceRepository>(), new DeviceCommandQueueOptions { CommandCreationEnabled = true },
            NullLogger<DeviceCommandService>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateCommandAsync(new CreateDeviceCommandRequest
        {
            DeviceId = Guid.NewGuid(),
            Action = "UNSAFE_RAW_COMMAND"
        }));

        commands.Verify(repository => repository.AddAsync(It.IsAny<DeviceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateCommandAsync_WhenCreationDisabled_RejectsBeforeDeviceLookupOrPersistence()
    {
        var commands = new Mock<IDeviceCommandRepository>(MockBehavior.Strict);
        var devices = new Mock<IDeviceRepository>(MockBehavior.Strict);
        var service = new DeviceCommandService(commands.Object, devices.Object,
            new DeviceCommandQueueOptions { CommandCreationEnabled = false },
            NullLogger<DeviceCommandService>.Instance);

        var error = await Assert.ThrowsAsync<DeviceCommandCreationDisabledException>(() =>
            service.CreateCommandAsync(new CreateDeviceCommandRequest
            {
                DeviceId = Guid.NewGuid(),
                Action = "START_PUMP"
            }));

        Assert.Contains("telemetry-only", error.Message);
        devices.VerifyNoOtherCalls();
        commands.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AcknowledgeAndCompleteCommandAsync_CompletesAtomicallyWithOneSave()
    {
        var now = DateTimeOffset.UtcNow;
        var command = new DeviceCommand(Guid.NewGuid(), "CMD-COMPLETE", "START_PUMP", now.AddSeconds(-10),
            expiresAtUtc: now.AddSeconds(10));
        var commands = new Mock<IDeviceCommandRepository>();
        commands.Setup(repository => repository.GetByIdAsync(command.Id, It.IsAny<CancellationToken>())).ReturnsAsync(command);
        commands.Setup(repository => repository.UpdateAsync(command, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        commands.Setup(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var service = new DeviceCommandService(commands.Object, Mock.Of<IDeviceRepository>(),
            new DeviceCommandQueueOptions(), NullLogger<DeviceCommandService>.Instance);

        var result = await service.AcknowledgeAndCompleteCommandAsync(command.Id, now);

        Assert.Equal(CommandStatus.Completed, result.Status);
        Assert.Equal(now, result.AcknowledgedAtUtc);
        Assert.Equal(now, result.CompletedAtUtc);
        commands.Verify(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AcknowledgeCommandAtAsync_RejectsTimestampAtOrAfterExpiryBeforeWrite()
    {
        var now = DateTimeOffset.UtcNow;
        var command = new DeviceCommand(Guid.NewGuid(), "CMD-EXPIRED", "START_PUMP", now.AddMinutes(-2),
            expiresAtUtc: now.AddSeconds(-1));
        var commands = new Mock<IDeviceCommandRepository>();
        commands.Setup(repository => repository.GetByIdAsync(command.Id, It.IsAny<CancellationToken>())).ReturnsAsync(command);
        var service = new DeviceCommandService(commands.Object, Mock.Of<IDeviceRepository>(),
            new DeviceCommandQueueOptions(), NullLogger<DeviceCommandService>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AcknowledgeCommandAtAsync(command.Id, now));

        commands.Verify(repository => repository.UpdateAsync(It.IsAny<DeviceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        commands.Verify(repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Device CreateOnlineDevice()
    {
        var now = DateTimeOffset.UtcNow;
        var device = new Device(Guid.NewGuid(), "ESP32_TEST-01", "Test device", now);
        device.MarkOnline(now);
        return device;
    }
}
