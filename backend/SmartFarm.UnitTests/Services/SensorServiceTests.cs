using Microsoft.Extensions.Logging;
using Moq;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.DTOs.Sensor;
using SmartFarm.Application.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using SmartFarm.Domain.Exceptions;

namespace SmartFarm.UnitTests.Services
{
    public class SensorServiceTests
    {
        private readonly Mock<ISensorReadingRepository> _sensorRepoMock;
        private readonly Mock<ISensorReadingAggregateRepository> _aggregateRepoMock;
        private readonly Mock<IDeviceRepository> _deviceRepoMock;
        private readonly Mock<ILogger<SensorService>> _loggerMock;
        private readonly SensorService _service;

        // Thiết bị mẫu để sử dụng trong test
        private static readonly Guid DeviceId = Guid.NewGuid();
        private static readonly DateTimeOffset NowUtc = DateTimeOffset.UtcNow;

        public SensorServiceTests()
        {
            _sensorRepoMock = new Mock<ISensorReadingRepository>();
            _aggregateRepoMock = new Mock<ISensorReadingAggregateRepository>();
            _deviceRepoMock = new Mock<IDeviceRepository>();
            _loggerMock = new Mock<ILogger<SensorService>>();

            _service = new SensorService(
                _sensorRepoMock.Object,
                _aggregateRepoMock.Object,
                _deviceRepoMock.Object,
                _loggerMock.Object);
        }

        // ── Helpers ───────────────────────────────────────────────────

        private static Device CreateActiveDevice()
        {
            var device = new Device(
                Guid.NewGuid(),
                "FARM-001",
                "Test Sensor Node",
                NowUtc);
            return device;
        }

        private static SensorReading CreateReading(SensorType type = SensorType.SoilMoisture, decimal value = 50m)
        {
            return new SensorReading(
                DeviceId,
                type,
                value,
                "%",
                NowUtc,
                NowUtc);
        }

        // ── RecordReadingAsync ────────────────────────────────────────

        [Fact]
        public async Task RecordReadingAsync_ValidRequest_ReturnsDto()
        {
            // Arrange
            var device = CreateActiveDevice();
            _deviceRepoMock
                .Setup(r => r.GetByIdAsync(DeviceId, default))
                .ReturnsAsync(device);
            _sensorRepoMock
                .Setup(r => r.AddAsync(It.IsAny<SensorReading>(), default))
                .Returns(Task.CompletedTask);
            _sensorRepoMock
                .Setup(r => r.SaveChangesAsync(default))
                .ReturnsAsync(1);

            var request = new CreateSensorReadingRequest
            {
                DeviceId = DeviceId,
                SensorType = SensorType.SoilMoisture,
                Value = 55m,
                Unit = "%",
                RecordedAtUtc = NowUtc
            };

            // Act
            var result = await _service.RecordReadingAsync(request);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(DeviceId, result.DeviceId);
            Assert.Equal(SensorType.SoilMoisture, result.SensorType);
            Assert.Equal(55m, result.Value);
            Assert.Equal("%", result.Unit);
        }

        [Fact]
        public async Task RecordReadingAsync_DeviceNotFound_ThrowsDeviceNotFoundException()
        {
            // Arrange
            _deviceRepoMock
                .Setup(r => r.GetByIdAsync(DeviceId, default))
                .ReturnsAsync((Device?)null);

            var request = new CreateSensorReadingRequest
            {
                DeviceId = DeviceId,
                SensorType = SensorType.AirTemperature,
                Value = 30m,
                Unit = "°C"
            };

            // Act & Assert
            await Assert.ThrowsAsync<DeviceNotFoundException>(
                () => _service.RecordReadingAsync(request));
        }

        [Fact]
        public async Task RecordReadingAsync_NullRequest_ThrowsArgumentNullException()
        {
            // Act & Assert
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => _service.RecordReadingAsync(null!));
        }

        // ── RecordReadingsBatchAsync ───────────────────────────────────

        [Fact]
        public async Task RecordReadingsBatchAsync_ValidBatch_ReturnsSavedCount()
        {
            // Arrange
            _sensorRepoMock
                .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<SensorReading>>(), default))
                .Returns(Task.CompletedTask);
            _sensorRepoMock
                .Setup(r => r.SaveChangesAsync(default))
                .ReturnsAsync(3);

            var requests = new List<CreateSensorReadingRequest>
            {
                new() { DeviceId = DeviceId, SensorType = SensorType.SoilMoisture,    Value = 45m, Unit = "%",  RecordedAtUtc = NowUtc },
                new() { DeviceId = DeviceId, SensorType = SensorType.AirTemperature,  Value = 28m, Unit = "°C", RecordedAtUtc = NowUtc },
                new() { DeviceId = DeviceId, SensorType = SensorType.AirHumidity,     Value = 70m, Unit = "%",  RecordedAtUtc = NowUtc },
            };

            // Act
            var count = await _service.RecordReadingsBatchAsync(requests);

            // Assert
            Assert.Equal(3, count);
        }

        [Fact]
        public async Task RecordReadingsBatchAsync_EmptyList_ReturnsZero()
        {
            // Act
            var count = await _service.RecordReadingsBatchAsync(new List<CreateSensorReadingRequest>());

            // Assert
            Assert.Equal(0, count);
            _sensorRepoMock.Verify(r => r.AddRangeAsync(It.IsAny<IEnumerable<SensorReading>>(), default), Times.Never);
        }

        // ── GetCurrentTelemetryAsync ──────────────────────────────────

        [Fact]
        public async Task GetCurrentTelemetryAsync_WithReadings_ReturnsTelemetryDto()
        {
            // Arrange
            var readings = new List<SensorReading>
            {
                CreateReading(SensorType.SoilMoisture,   55m),
                CreateReading(SensorType.AirTemperature, 28m),
                CreateReading(SensorType.AirHumidity,    72m),
                CreateReading(SensorType.WaterLevel,     80m),
            };

            _sensorRepoMock
                .Setup(r => r.GetLatestByDeviceIdAsync(DeviceId, 30, default))
                .ReturnsAsync(readings);

            // Act
            var telemetry = await _service.GetCurrentTelemetryAsync(DeviceId);

            // Assert
            Assert.Equal(DeviceId, telemetry.DeviceId);
            Assert.Equal(55m, telemetry.SoilMoisture);
            Assert.Equal(28m, telemetry.AirTemperature);
            Assert.Equal(72m, telemetry.AirHumidity);
            Assert.Null(telemetry.WaterTemperature);
            Assert.Equal(80m, telemetry.WaterLevel);
        }

        [Fact]
        public async Task GetCurrentTelemetryAsync_NoReadings_ReturnsEmptyTelemetry()
        {
            // Arrange
            _sensorRepoMock
                .Setup(r => r.GetLatestByDeviceIdAsync(DeviceId, 30, default))
                .ReturnsAsync(new List<SensorReading>());

            // Act
            var telemetry = await _service.GetCurrentTelemetryAsync(DeviceId);

            // Assert
            Assert.Equal(DeviceId, telemetry.DeviceId);
            Assert.Null(telemetry.SoilMoisture);
            Assert.Null(telemetry.AirTemperature);
            Assert.Null(telemetry.LastUpdatedAtUtc);
        }

        // ── GetSensorHistoryAsync ─────────────────────────────────────

        [Fact]
        public async Task GetSensorHistoryAsync_ReturnsHistoryDto()
        {
            // Arrange
            var from = NowUtc.AddHours(-24);
            var readings = new List<SensorReading>
            {
                CreateReading(SensorType.SoilMoisture, 40m),
                CreateReading(SensorType.SoilMoisture, 50m),
            };

            _sensorRepoMock
                .Setup(r => r.GetByDeviceIdAndRangeAsync(DeviceId, SensorType.SoilMoisture, from, NowUtc, default))
                .ReturnsAsync(readings);

            // Act
            var history = await _service.GetSensorHistoryAsync(DeviceId, SensorType.SoilMoisture, from, NowUtc);

            // Assert
            Assert.Equal(DeviceId, history.DeviceId);
            Assert.Equal(SensorType.SoilMoisture, history.SensorType);
            Assert.Equal(2, history.DataPoints.Count);
        }

        [Fact]
        public async Task GetSensorHistoryAsync_StillRejectsRangesOverSevenDays()
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => _service.GetSensorHistoryAsync(
                    DeviceId, SensorType.AirTemperature, NowUtc.AddDays(-7).AddTicks(-1), NowUtc));
            _sensorRepoMock.VerifyNoOtherCalls();
        }

        // ── GetAggregatesAsync ────────────────────────────────────────

        [Fact]
        public async Task GetAggregatesAsync_ReturnsMappedAggregateDtos()
        {
            // Arrange
            var from = NowUtc.AddDays(-7);
            var aggregates = new List<SensorReadingAggregate>
            {
                new SensorReadingAggregate
                {
                    Id = Guid.NewGuid(),
                    DeviceId = DeviceId,
                    SensorType = SensorType.AirTemperature,
                    HourBucket = NowUtc.AddHours(-2),
                    MinValue = 22.5m,
                    AvgValue = 25.0m,
                    MaxValue = 27.5m,
                    SampleCount = 12,
                    Unit = "°C",
                    AggregatedAtUtc = NowUtc
                }
            };

            _aggregateRepoMock
                .Setup(r => r.GetAggregatesAsync(
                    DeviceId,
                    SensorType.AirTemperature,
                    HourlySensorAggregationMath.GetCompleteBucketRange(from, NowUtc).FromInclusive,
                    HourlySensorAggregationMath.GetCompleteBucketRange(from, NowUtc).ToExclusive,
                    default))
                .ReturnsAsync(aggregates);

            // Act
            var result = await _service.GetAggregatesAsync(DeviceId, SensorType.AirTemperature, from, NowUtc);

            // Assert
            Assert.Single(result);
            Assert.Equal(22.5m, result[0].MinValue);
            Assert.Equal(25.0m, result[0].AvgValue);
            Assert.Equal(27.5m, result[0].MaxValue);
            Assert.Equal(12, result[0].SampleCount);
        }

        [Fact]
        public async Task GetAggregatesAsync_FromGreaterThanTo_ThrowsArgumentException()
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.GetAggregatesAsync(DeviceId, null, NowUtc, NowUtc.AddHours(-1)));
        }

        [Fact]
        public async Task GetAggregatesAsync_RejectsRangesOver90Days()
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => _service.GetAggregatesAsync(DeviceId, null, NowUtc.AddDays(-91), NowUtc));
            _aggregateRepoMock.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task GetAggregatesAsync_WaterLevelDoesNotExposeAverage()
        {
            var bucket = HourlySensorAggregationMath.FloorToUtcHour(NowUtc).AddHours(-2);
            _aggregateRepoMock
                .Setup(r => r.GetAggregatesAsync(
                    DeviceId, SensorType.WaterLevel, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), default))
                .ReturnsAsync(new[]
                {
                    new SensorReadingAggregate
                    {
                        Id = Guid.NewGuid(), DeviceId = DeviceId, SensorType = SensorType.WaterLevel,
                        HourBucket = bucket, AvgValue = 50m, MinValue = 0m, MaxValue = 100m,
                        SampleCount = 4, Unit = "%", AggregatedAtUtc = NowUtc
                    }
                });

            var result = await _service.GetAggregatesAsync(
                DeviceId, SensorType.WaterLevel, NowUtc.AddDays(-1), NowUtc);

            var aggregate = Assert.Single(result);
            Assert.Null(aggregate.AvgValue);
            Assert.Equal(0m, aggregate.MinValue);
            Assert.Equal(100m, aggregate.MaxValue);
            Assert.Equal(4, aggregate.SampleCount);
        }

        [Fact]
        public async Task GetAggregatesAsync_UsesCompleteUtcHourBucketsAndReturnsGapsAsGaps()
        {
            var from = new DateTimeOffset(2026, 12, 1, 10, 15, 0, TimeSpan.Zero);
            var to = new DateTimeOffset(2026, 12, 1, 13, 40, 0, TimeSpan.Zero);
            var expected = HourlySensorAggregationMath.GetCompleteBucketRange(from, to);
            var actual = new[]
            {
                new SensorReadingAggregate { Id = Guid.NewGuid(), DeviceId = DeviceId, SensorType = SensorType.AirHumidity,
                    HourBucket = expected.FromInclusive, AvgValue = 42m, MinValue = 40m, MaxValue = 44m,
                    SampleCount = 2, Unit = "%", AggregatedAtUtc = to },
                new SensorReadingAggregate { Id = Guid.NewGuid(), DeviceId = DeviceId, SensorType = SensorType.AirHumidity,
                    HourBucket = expected.FromInclusive.AddHours(2), AvgValue = 60m, MinValue = 58m, MaxValue = 62m,
                    SampleCount = 2, Unit = "%", AggregatedAtUtc = to }
            };
            _aggregateRepoMock.Setup(r => r.GetAggregatesAsync(DeviceId, SensorType.AirHumidity,
                    expected.FromInclusive, expected.ToExclusive, default))
                .ReturnsAsync(actual);

            var result = await _service.GetAggregatesAsync(DeviceId, SensorType.AirHumidity, from, to);

            Assert.Equal(2, result.Count);
            Assert.Equal(expected.FromInclusive, result[0].HourBucket);
            Assert.Equal(expected.FromInclusive.AddHours(2), result[1].HourBucket);
        }
    }
}
