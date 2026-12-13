using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Camera;
using SmartFarm.Application.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.UnitTests.Services;

public sealed class CameraServiceTests
{
    private readonly Mock<ICameraRepository> _repository = new(MockBehavior.Strict);
    private readonly Mock<ICameraProviderRegistry> _providers = new(MockBehavior.Strict);
    private readonly Mock<ICameraSnapshotStore> _store = new(MockBehavior.Strict);
    private readonly Guid _ownerId = Guid.NewGuid();

    [Fact]
    public async Task Create_DefaultsCameraDisabled_AndScopesOwner()
    {
        ICameraProvider provider = new FakeProvider("yard", "secret-provider-type");
        _providers.Setup(x => x.TryGet("yard", out provider)).Returns(true);
        _repository.Setup(x => x.AddIfDeviceOwnedAsync(It.IsAny<Camera>(), CancellationToken.None))
            .ReturnsAsync(true);
        var service = CreateService(enabled: true);

        var result = await service.CreateAsync(_ownerId, new CameraCreateRequest("Back yard", "yard", null));

        Assert.Equal(_ownerId, result.OwnerId);
        Assert.False(result.IsEnabled);
        Assert.Equal("Disabled", result.ConnectionStatus);
        Assert.Equal("secret-provider-type", result.ProviderType);
        _repository.Verify(x => x.AddIfDeviceOwnedAsync(It.Is<Camera>(c => c.OwnerId == _ownerId && !c.IsEnabled), CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task Create_WhenFeatureOffFailsClosedBeforeRepositoryWrite()
    {
        var service = CreateService(enabled: false);

        var error = await Assert.ThrowsAsync<CameraServiceException>(() =>
            service.CreateAsync(_ownerId, new CameraCreateRequest("Camera", "yard", null)));

        Assert.Equal("CAMERA_MONITORING_DISABLED", error.Code);
        Assert.Equal(409, error.StatusCode);
        _repository.VerifyNoOtherCalls();
        _providers.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Create_WithUnownedAssociatedDeviceIsRejected()
    {
        var deviceId = Guid.NewGuid();
        ICameraProvider provider = new FakeProvider("yard", "ESP32-CAM");
        _providers.Setup(x => x.TryGet("yard", out provider)).Returns(true);
        _repository.Setup(x => x.AddIfDeviceOwnedAsync(It.IsAny<Camera>(), CancellationToken.None)).ReturnsAsync(false);
        var service = CreateService(enabled: true);

        var error = await Assert.ThrowsAsync<CameraServiceException>(() =>
            service.CreateAsync(_ownerId, new CameraCreateRequest("Camera", "yard", deviceId)));

        Assert.Equal("CAMERA_DEVICE_NOT_OWNED", error.Code);
        Assert.Equal(404, error.StatusCode);
    }

    [Fact]
    public async Task GetPagedPassesOnlyCurrentOwnerToRepository()
    {
        _repository.Setup(x => x.GetPagedAsync(_ownerId, 1, 100, CancellationToken.None))
            .ReturnsAsync(((IReadOnlyList<Camera>)Array.Empty<Camera>(), 0));
        var page = await CreateService(enabled: false).GetPagedAsync(_ownerId, 0, 500);
        Assert.Equal(1, page.PageIndex);
        Assert.Equal(100, page.PageSize);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task StatusProviderFailurePersistsOfflineWithoutExposingProviderException()
    {
        var camera = EnabledCamera();
        ICameraProvider provider = new FakeProvider("yard", "ESP32-CAM") { StatusException = new CameraProviderException("sensitive upstream details") };
        _providers.Setup(x => x.TryGet("yard", out provider)).Returns(true);
        _repository.Setup(x => x.GetOwnedAsync(camera.Id, _ownerId, CancellationToken.None)).ReturnsAsync(camera);
        _repository.Setup(x => x.SaveChangesAsync(CancellationToken.None)).Returns(Task.CompletedTask);
        var status = await CreateService(enabled: true).CheckStatusAsync(camera.Id, _ownerId);

        Assert.NotNull(status);
        Assert.Equal("Offline", status.ConnectionStatus);
        Assert.Equal(CameraConnectionStatus.Offline, camera.ConnectionStatus);
        _repository.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task SnapshotProviderTimeoutReturnsStructured503()
    {
        var camera = EnabledCamera();
        ICameraProvider provider = new FakeProvider("yard", "ESP32-CAM") { CaptureException = new TimeoutException("private details") };
        _providers.Setup(x => x.TryGet("yard", out provider)).Returns(true);
        _repository.Setup(x => x.GetOwnedAsync(camera.Id, _ownerId, CancellationToken.None)).ReturnsAsync(camera);
        var error = await Assert.ThrowsAsync<CameraServiceException>(() =>
            CreateService(enabled: true).CaptureSnapshotAsync(camera.Id, _ownerId));

        Assert.Equal("CAMERA_PROVIDER_UNAVAILABLE", error.Code);
        Assert.Equal(503, error.StatusCode);
        Assert.DoesNotContain("private details", error.Message);
    }

    [Fact]
    public async Task StreamProviderReadFailureReturnsStructured503WithoutLeakingDetails()
    {
        var camera = EnabledCamera();
        ICameraProvider provider = new FakeProvider("yard", "ESP32-CAM") { StreamException = new IOException("private upstream details") };
        _providers.Setup(x => x.TryGet("yard", out provider)).Returns(true);
        _repository.Setup(x => x.GetOwnedAsync(camera.Id, _ownerId, CancellationToken.None)).ReturnsAsync(camera);

        var error = await Assert.ThrowsAsync<CameraServiceException>(() =>
            CreateService(enabled: true).OpenStreamAsync(camera.Id, _ownerId));

        Assert.Equal("CAMERA_PROVIDER_UNAVAILABLE", error.Code);
        Assert.Equal(503, error.StatusCode);
        Assert.DoesNotContain("private upstream details", error.Message);
    }

    [Fact]
    public async Task CrossOwnerSnapshotLookupDoesNotQuerySnapshotRepository()
    {
        var cameraId = Guid.NewGuid();
        _repository.Setup(x => x.GetOwnedAsync(cameraId, _ownerId, CancellationToken.None)).ReturnsAsync((Camera?)null);
        var result = await CreateService(enabled: true).GetSnapshotAsync(cameraId, Guid.NewGuid(), _ownerId);
        Assert.Null(result);
        _repository.Verify(x => x.GetSnapshotAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UploadSnapshotStoresServerSourceWithoutContactingPhysicalProvider()
    {
        var camera = EnabledCamera();
        _repository.Setup(x => x.GetOwnedAsync(camera.Id, _ownerId, CancellationToken.None)).ReturnsAsync(camera);
        _store.Setup(x => x.StoreJpegAsync(It.IsAny<Stream>(), CancellationToken.None))
            .ReturnsAsync(new StoredCameraImage("generated.jpg", 64));
        CameraSnapshot? added = null;
        _repository.Setup(x => x.AddSnapshotAsync(It.IsAny<CameraSnapshot>(), CancellationToken.None))
            .Callback<CameraSnapshot, CancellationToken>((snapshot, _) => added = snapshot).Returns(Task.CompletedTask);
        _repository.Setup(x => x.SaveChangesAsync(CancellationToken.None)).Returns(Task.CompletedTask);
        var before = DateTimeOffset.UtcNow;

        var result = await CreateService(enabled: true).UploadSnapshotAsync(camera.Id, _ownerId,
            new MemoryStream([0xFF, 0xD8, 0xFF, 0xD9]), 4, "image/jpeg");

        var after = DateTimeOffset.UtcNow;
        Assert.NotNull(result);
        Assert.Equal("SCREEN_CAPTURE", result.CaptureSource);
        Assert.Equal("generated.jpg", added?.StorageFileName);
        Assert.Equal(CameraSnapshotCaptureSource.ScreenCapture, added?.CaptureSource);
        Assert.InRange(result.CreatedAtUtc, before, after);
        _repository.Verify(x => x.GetOwnedAsync(camera.Id, _ownerId, CancellationToken.None), Times.Once);
        _providers.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadSnapshotRejectsOversizeAndWrongContentTypeBeforeStorage()
    {
        var camera = EnabledCamera();
        ICameraProvider provider = new FakeProvider("yard", "ESP32-CAM");
        _providers.Setup(x => x.TryGet("yard", out provider)).Returns(true);
        _repository.Setup(x => x.GetOwnedAsync(camera.Id, _ownerId, CancellationToken.None)).ReturnsAsync(camera);
        var service = CreateService(enabled: true);

        var oversized = await Assert.ThrowsAsync<CameraServiceException>(() => service.UploadSnapshotAsync(camera.Id, _ownerId,
            Stream.Null, 5_242_881, "image/jpeg"));
        var wrongType = await Assert.ThrowsAsync<CameraServiceException>(() => service.UploadSnapshotAsync(camera.Id, _ownerId,
            Stream.Null, 4, "image/png"));

        Assert.Equal(413, oversized.StatusCode);
        Assert.Equal(400, wrongType.StatusCode);
        _store.Verify(x => x.StoreJpegAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UploadSnapshotDoesNotReadOrWriteForUnownedCamera()
    {
        var cameraId = Guid.NewGuid();
        _repository.Setup(x => x.GetOwnedAsync(cameraId, _ownerId, CancellationToken.None)).ReturnsAsync((Camera?)null);

        var result = await CreateService(enabled: true).UploadSnapshotAsync(cameraId, _ownerId,
            Stream.Null, 4, "image/jpeg");

        Assert.Null(result);
        _store.Verify(x => x.StoreJpegAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(x => x.AddSnapshotAsync(It.IsAny<CameraSnapshot>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private CameraService CreateService(bool enabled) => new(
        _repository.Object, _providers.Object, _store.Object,
        Options.Create(new CameraMonitoringOptions { Enabled = enabled }));

    private Camera EnabledCamera()
    {
        var camera = new Camera(_ownerId, "Back yard", "yard", null, DateTimeOffset.UtcNow.AddMinutes(-1));
        camera.Update("Back yard", "yard", null, true, DateTimeOffset.UtcNow);
        return camera;
    }

    private sealed class FakeProvider(string key, string type) : ICameraProvider
    {
        public CameraProviderDescriptor Descriptor { get; } = new(key, "Yard camera", type, true, true);
        public Exception? StatusException { get; set; }
        public Exception? CaptureException { get; set; }
        public Exception? StreamException { get; set; }
        public Task<CameraProviderStatus> CheckStatusAsync(CancellationToken cancellationToken) => StatusException is null
            ? Task.FromResult(new CameraProviderStatus(true, DateTimeOffset.UtcNow))
            : Task.FromException<CameraProviderStatus>(StatusException);
        public Task<CameraImage> CaptureSnapshotAsync(CancellationToken cancellationToken) => CaptureException is null
            ? Task.FromResult(new CameraImage(new MemoryStream([0xFF, 0xD8, 0xFF, 0xD9]), 4, "image/jpeg"))
            : Task.FromException<CameraImage>(CaptureException);
        public Task<CameraStreamLease> OpenStreamAsync(CancellationToken cancellationToken) => StreamException is null
            ? throw new NotImplementedException()
            : Task.FromException<CameraStreamLease>(StreamException);
    }
}
