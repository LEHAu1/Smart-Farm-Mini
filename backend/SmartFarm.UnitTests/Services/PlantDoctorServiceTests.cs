using Moq;
using OpenCvSharp;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.PlantDoctor;
using SmartFarm.Application.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using SmartFarm.Application.DTOs.Camera;
using SmartFarm.Infrastructure.PlantDoctor;

namespace SmartFarm.UnitTests.Services;

public sealed class PlantDoctorServiceTests
{
    [Fact]
    public async Task SmartScanIgnoresTelemetryTimestampOnlyChanges()
    {
        var now = DateTimeOffset.UtcNow;
        var owner = Guid.NewGuid(); var deviceId = Guid.NewGuid(); var profile = new PlantProfile(owner, deviceId, "Basil", "Ocimum basilicum", null, null, null, null, null, null, now.AddDays(-1));
        var cameraId = Guid.NewGuid(); var previousSnapshotId = Guid.NewGuid(); var currentSnapshotId = Guid.NewGuid();
        var previousTime = now.AddMinutes(-2); var latestTime = now.AddSeconds(-1);
        var priorEvidence = new[] { new PlantTelemetryEvidence($"sensor:{(byte)SensorType.AirTemperature}:{previousTime.ToUnixTimeMilliseconds()}", SensorType.AirTemperature, 22.5m, "°C", previousTime) };
        var priorScan = new PlantDoctorScan(owner, profile.Id, cameraId, previousSnapshotId, PlantDoctorScanMode.Manual,
            PlantDoctorScanStatus.Complete, 50, 120, 0, 0.8, 128, 128, "Usable", false, "Observed leaf.", "[]", "[]", "[]",
            System.Text.Json.JsonSerializer.Serialize(priorEvidence, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
            "qwen3-vl:4b-instruct", "plant-doctor-v1", 200, previousTime);

        var repository = new Mock<IPlantDoctorRepository>();
        repository.Setup(x => x.GetProfileAsync(profile.Id, owner, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        repository.Setup(x => x.GetRecentReadingsAsync(deviceId, It.IsAny<DateTimeOffset>(), 500, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SensorReading(deviceId, SensorType.AirTemperature, 22.5m, "°C", latestTime, latestTime)]);
        repository.Setup(x => x.GetRecentScansAsync(profile.Id, owner, 1, It.IsAny<CancellationToken>())).ReturnsAsync([priorScan]);
        repository.Setup(x => x.GetActiveAlertsAsync(profile.Id, owner, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<PlantDoctorAlert>());
        PlantDoctorScan? stored = null;
        repository.Setup(x => x.AddScanAsync(It.IsAny<PlantDoctorScan>(), It.IsAny<CancellationToken>()))
            .Callback<PlantDoctorScan, CancellationToken>((scan, _) => stored = scan).Returns(Task.CompletedTask);

        using var image = new Mat(128, 128, MatType.CV_8UC3, Scalar.All(70));
        for (var y = 0; y < 128; y += 16)
            for (var x = 0; x < 128; x += 16)
                if ((x / 16 + y / 16) % 2 == 0) Cv2.Rectangle(image, new Rect(x, y, 16, 16), Scalar.All(220), -1);
        Assert.True(Cv2.ImEncode(".jpg", image, out var jpeg));

        var cameras = new Mock<ICameraService>();
        cameras.Setup(x => x.GetSnapshotAsync(cameraId, previousSnapshotId, owner, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new CameraSnapshotDto(previousSnapshotId, cameraId, jpeg.Length, previousTime, "test-fixture"), "previous.jpg"));
        cameras.Setup(x => x.GetSnapshotAsync(cameraId, currentSnapshotId, owner, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new CameraSnapshotDto(currentSnapshotId, cameraId, jpeg.Length, now, "test-fixture"), "current.jpg"));
        cameras.Setup(x => x.GetAsync(cameraId, owner, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CameraDto(cameraId, owner, deviceId, "Garden", "local", "Test", true, "Online", now, now));
        cameras.Setup(x => x.OpenSnapshotAsync("previous.jpg", It.IsAny<CancellationToken>())).ReturnsAsync(() => new MemoryStream(jpeg));
        cameras.Setup(x => x.OpenSnapshotAsync("current.jpg", It.IsAny<CancellationToken>())).ReturnsAsync(() => new MemoryStream(jpeg));

        var model = new Mock<ILocalPlantModel>();
        model.SetupGet(x => x.ModelTag).Returns("qwen3-vl:4b-instruct");
        var knowledge = new Mock<IPlantKnowledgeRetriever>();
        knowledge.Setup(x => x.Retrieve(It.IsAny<string>(), It.IsAny<int>())).Returns(Array.Empty<PlantKnowledgeChunk>());
        var service = new PlantDoctorService(repository.Object, cameras.Object, new OpenCvPlantImageAnalyzer(), knowledge.Object, model.Object, TimeProvider.System);

        var response = await service.ScanAsync(owner, profile.Id, cameraId, currentSnapshotId, PlantDoctorScanMode.Smart, CancellationToken.None);

        Assert.Equal(PlantDoctorScanStatus.NoChange, response.Status);
        Assert.NotNull(stored);
        model.Verify(x => x.AssessImageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<PlantKnowledgeChunk>>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ProfileCreationRequiresAnActiveDeviceOwnedByCaller()
    {
        var repo = new Mock<IPlantDoctorRepository>();
        repo.Setup(x => x.IsOwnedActiveDeviceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var service = Create(repo.Object);
        await Assert.ThrowsAsync<PlantDoctorServiceException>(() => service.CreateProfileAsync(Guid.NewGuid(),
            new PlantProfileInput("Basil", "Ocimum basilicum", null, null, null, null, null, null), Guid.NewGuid(), CancellationToken.None));
        repo.Verify(x => x.TryAddProfileWithinQuotaAsync(It.IsAny<PlantProfile>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ProfileCreationEnforcesPerOwnerActiveProfileQuota()
    {
        var owner = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var repo = new Mock<IPlantDoctorRepository>();
        repo.Setup(x => x.IsOwnedActiveDeviceAsync(deviceId, owner, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        repo.Setup(x => x.TryAddProfileWithinQuotaAsync(It.IsAny<PlantProfile>(), 20, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var service = Create(repo.Object);

        var error = await Assert.ThrowsAsync<PlantDoctorServiceException>(() => service.CreateProfileAsync(owner,
            new PlantProfileInput("Basil", "Ocimum basilicum", null, null, null, null, null, null), deviceId, CancellationToken.None));

        Assert.Equal("PLANT_PROFILE_LIMIT", error.Code);
        Assert.Equal(429, error.StatusCode);
        repo.Verify(x => x.TryAddProfileWithinQuotaAsync(It.IsAny<PlantProfile>(), 20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ProfileCreationPersistsWhenOwnerQuotaAllowsIt()
    {
        var owner = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        PlantProfile? persisted = null;
        var repo = new Mock<IPlantDoctorRepository>();
        repo.Setup(x => x.IsOwnedActiveDeviceAsync(deviceId, owner, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        repo.Setup(x => x.TryAddProfileWithinQuotaAsync(It.IsAny<PlantProfile>(), 20, It.IsAny<CancellationToken>()))
            .Callback<PlantProfile, int, CancellationToken>((profile, _, _) => persisted = profile)
            .ReturnsAsync(true);

        var response = await Create(repo.Object).CreateProfileAsync(owner,
            new PlantProfileInput("Basil", "Ocimum basilicum", null, null, null, null, null, null), deviceId, CancellationToken.None);

        Assert.NotNull(persisted);
        Assert.Equal(owner, persisted!.OwnerId);
        Assert.Equal(deviceId, response.DeviceId);
        Assert.Equal(persisted.Id, response.Id);
    }

    [Fact]
    public async Task ChatPersistsAnUncertainAnswerWhenModelCitesEvidenceNotProvided()
    {
        var owner = Guid.NewGuid(); var profileId = Guid.NewGuid(); var profile = new PlantProfile(owner, Guid.NewGuid(), "Basil", "Ocimum basilicum", null, null, null, null, null, null, DateTimeOffset.UtcNow.AddMinutes(-1));
        var repo = new Mock<IPlantDoctorRepository>();
        repo.Setup(x => x.GetProfileAsync(profileId, owner, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        repo.Setup(x => x.GetRecentReadingsAsync(profile.DeviceId, It.IsAny<DateTimeOffset>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<SensorReading>());
        PlantDoctorChatMessage? savedAssistant = null;
        repo.Setup(x => x.AddChatMessagesAsync(It.IsAny<PlantDoctorChatMessage>(), It.IsAny<PlantDoctorChatMessage>(), It.IsAny<CancellationToken>()))
            .Callback<PlantDoctorChatMessage, PlantDoctorChatMessage, CancellationToken>((_, assistant, _) => savedAssistant = assistant).Returns(Task.CompletedTask);
        var source = new PlantKnowledgeChunk("local-source", "Plant care", "Use history.", "https://extension.example/plant-care");
        var knowledge = new Mock<IPlantKnowledgeRetriever>(); knowledge.Setup(x => x.Retrieve(It.IsAny<string>(), It.IsAny<int>())).Returns([source]);
        var model = new Mock<ILocalPlantModel>();
        model.Setup(x => x.ChatAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<PlantKnowledgeChunk>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantModelAssessment("Unsupported claim", [], [], 0.9, false, ["invented"], []));
        var service = new PlantDoctorService(repo.Object, Mock.Of<ICameraService>(), Mock.Of<IPlantImageAnalyzer>(), knowledge.Object, model.Object, TimeProvider.System);

        var response = await service.ChatAsync(owner, profileId, "Why is it drooping?", CancellationToken.None);
        Assert.True(response.Uncertain);
        Assert.Contains("unavailable", response.Content, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(response.Sources);
        Assert.NotNull(savedAssistant);
        Assert.True(savedAssistant!.IsUncertain);
    }

    [Fact]
    public async Task ChatUsesLatestScanAsClearlyUnverifiedHistoryContext()
    {
        var now = DateTimeOffset.UtcNow;
        var owner = Guid.NewGuid(); var profileId = Guid.NewGuid();
        var profile = new PlantProfile(owner, Guid.NewGuid(), "Tomato", "Solanum lycopersicum", null, null, null, null, null, null, now.AddMinutes(-1));
        var priorScan = new PlantDoctorScan(owner, profileId, Guid.NewGuid(), Guid.NewGuid(), PlantDoctorScanMode.Manual,
            PlantDoctorScanStatus.Uncertain, 80, 120, 1, 0.4, 128, 128, "Usable", true, "Brown spots were recorded.",
            "[\"Brown discoloration appears on the leaf.\"]", "[]", "[]", "[]", "qwen3-vl:2b-instruct-q4_K_M", "plant-doctor-v9", 4000, now.AddMinutes(-2));
        var repo = new Mock<IPlantDoctorRepository>();
        repo.Setup(x => x.GetProfileAsync(profileId, owner, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        repo.Setup(x => x.GetRecentReadingsAsync(profile.DeviceId, It.IsAny<DateTimeOffset>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<SensorReading>());
        repo.Setup(x => x.GetRecentScansAsync(profileId, owner, 1, It.IsAny<CancellationToken>())).ReturnsAsync([priorScan]);
        repo.Setup(x => x.AddChatMessagesAsync(It.IsAny<PlantDoctorChatMessage>(), It.IsAny<PlantDoctorChatMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        string? modelContext = null; string? retrievalQuery = null;
        var source = new PlantKnowledgeChunk("plant-diagnosis", "Plant diagnosis", "Compare leaf symptoms with reliable evidence.", "https://example.test/diagnosis");
        var knowledge = new Mock<IPlantKnowledgeRetriever>();
        knowledge.Setup(x => x.Retrieve(It.IsAny<string>(), It.IsAny<int>())).Callback<string, int>((query, _) => retrievalQuery = query).Returns([source]);
        var model = new Mock<ILocalPlantModel>(); model.SetupGet(x => x.ModelTag).Returns("qwen3-vl:2b-instruct-q4_K_M");
        model.Setup(x => x.ChatAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<PlantKnowledgeChunk>>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, string, IReadOnlyList<PlantKnowledgeChunk>, CancellationToken>((context, _, _, _, _) => modelContext = context)
            .ReturnsAsync(new PlantModelAssessment("The prior scan is inconclusive.", [], [], 0.4, true, [], []));
        var service = new PlantDoctorService(repo.Object, Mock.Of<ICameraService>(), Mock.Of<IPlantImageAnalyzer>(), knowledge.Object, model.Object, TimeProvider.System);

        var response = await service.ChatAsync(owner, profileId, "Can the recent photo confirm a disease?", CancellationToken.None);

        Assert.True(response.Uncertain);
        Assert.Contains("Brown spots were recorded", modelContext, StringComparison.Ordinal);
        Assert.Contains("unverified context, not an image attached to this chat", modelContext, StringComparison.Ordinal);
        Assert.Contains("prior scan record", modelContext, StringComparison.Ordinal);
        Assert.Contains("Brown spots", retrievalQuery, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManualScanPersistsRuleAlertsWithoutCreatingAnyCommandDependency()
    {
        var now = DateTimeOffset.UtcNow;
        var owner = Guid.NewGuid(); var deviceId = Guid.NewGuid(); var profile = new PlantProfile(owner, deviceId, "Basil", "Ocimum basilicum", null, null, 18, 25, 35, 70, now.AddDays(-2));
        var repository = new Mock<IPlantDoctorRepository>();
        repository.Setup(x => x.GetProfileAsync(profile.Id, owner, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        var readings = new[]
        {
            new SensorReading(deviceId, SensorType.AirTemperature, 31, "°C", now.AddMinutes(-2), now.AddMinutes(-1)),
            new SensorReading(deviceId, SensorType.WaterLevel, 0, "binary", now.AddMinutes(-2), now.AddMinutes(-1)),
            new SensorReading(deviceId, SensorType.SoilMoisture, 45, "%", now.AddMinutes(-2), now.AddMinutes(-1))
        };
        repository.Setup(x => x.GetRecentReadingsAsync(deviceId, It.IsAny<DateTimeOffset>(), 500, It.IsAny<CancellationToken>())).ReturnsAsync(readings);
        repository.Setup(x => x.GetRecentScansAsync(profile.Id, owner, 1, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<PlantDoctorScan>());
        repository.Setup(x => x.GetActiveAlertsAsync(profile.Id, owner, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<PlantDoctorAlert>());
        IReadOnlyList<PlantDoctorAlert> createdAlerts = [];
        repository.Setup(x => x.AddAlertsAsync(It.IsAny<IReadOnlyList<PlantDoctorAlert>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<PlantDoctorAlert>, CancellationToken>((alerts, _) => createdAlerts = alerts).Returns(Task.CompletedTask);
        PlantDoctorScan? storedScan = null;
        repository.Setup(x => x.AddScanAsync(It.IsAny<PlantDoctorScan>(), It.IsAny<CancellationToken>()))
            .Callback<PlantDoctorScan, CancellationToken>((scan, _) => storedScan = scan).Returns(Task.CompletedTask);

        var cameraId = Guid.NewGuid(); var snapshotId = Guid.NewGuid();
        var cameraService = new Mock<ICameraService>();
        cameraService.Setup(x => x.GetSnapshotAsync(cameraId, snapshotId, owner, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new CameraSnapshotDto(snapshotId, cameraId, 200, now, "test-fixture"), "snap.jpg"));
        cameraService.Setup(x => x.GetAsync(cameraId, owner, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CameraDto(cameraId, owner, deviceId, "Garden", "local", "Test", true, "Online", now, now));
        using var image = new Mat(128, 128, MatType.CV_8UC3, Scalar.All(70));
        for (var y = 0; y < 128; y += 16) for (var x = 0; x < 128; x += 16) if ((x / 16 + y / 16) % 2 == 0) Cv2.Rectangle(image, new Rect(x, y, 16, 16), Scalar.All(220), -1);
        Assert.True(Cv2.ImEncode(".jpg", image, out var jpeg));
        cameraService.Setup(x => x.OpenSnapshotAsync("snap.jpg", It.IsAny<CancellationToken>())).ReturnsAsync(new MemoryStream(jpeg));
        var imageAnalyzer = new OpenCvPlantImageAnalyzer();
        var source = new PlantKnowledgeChunk("local-test-source", "Test reference", "Only test evidence.", "https://extension.example.test/test");
        var knowledge = new Mock<IPlantKnowledgeRetriever>(); knowledge.Setup(x => x.Retrieve(It.IsAny<string>(), It.IsAny<int>())).Returns([source]);
        var model = new Mock<ILocalPlantModel>(); model.Setup(x => x.AssessImageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<PlantKnowledgeChunk>>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantModelAssessment("Visible evidence is limited.", [], [], 0.7, false, [source.Id], []));

        var service = new PlantDoctorService(repository.Object, cameraService.Object, imageAnalyzer, knowledge.Object, model.Object, TimeProvider.System);
        var response = await service.ScanAsync(owner, profile.Id, cameraId, snapshotId, PlantDoctorScanMode.Manual, CancellationToken.None);
        Assert.Equal(PlantDoctorScanStatus.Complete, response.Status);
        Assert.NotNull(storedScan);
        Assert.Contains(createdAlerts, x => x.RuleCode == "TEMPERATURE_OUTSIDE_PROFILE");
        Assert.Contains(createdAlerts, x => x.RuleCode == "WATER_LEVEL_LOW");
        Assert.Contains(createdAlerts, x => x.RuleCode == "SOIL_CALIBRATION_UNKNOWN");
    }

    private static PlantDoctorService Create(IPlantDoctorRepository repo) => new(repo, Mock.Of<ICameraService>(),
        Mock.Of<IPlantImageAnalyzer>(), Mock.Of<IPlantKnowledgeRetriever>(), Mock.Of<ILocalPlantModel>(), TimeProvider.System);
}
