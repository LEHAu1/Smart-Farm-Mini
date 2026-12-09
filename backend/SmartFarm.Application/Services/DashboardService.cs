using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Alert;
using SmartFarm.Application.DTOs.Dashboard;
using SmartFarm.Application.DTOs.Irrigation;
using SmartFarm.Domain.Enums;

namespace SmartFarm.Application.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly IDeviceRepository _deviceRepository;
        private readonly ISensorReadingRepository _sensorReadingRepository;
        private readonly IIrrigationLogRepository _irrigationLogRepository;
        private readonly IAlertRepository _alertRepository;

        public DashboardService(
            IDeviceRepository deviceRepository,
            ISensorReadingRepository sensorReadingRepository,
            IIrrigationLogRepository irrigationLogRepository,
            IAlertRepository alertRepository)
        {
            _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
            _sensorReadingRepository = sensorReadingRepository ?? throw new ArgumentNullException(nameof(sensorReadingRepository));
            _irrigationLogRepository = irrigationLogRepository ?? throw new ArgumentNullException(nameof(irrigationLogRepository));
            _alertRepository = alertRepository ?? throw new ArgumentNullException(nameof(alertRepository));
        }

        public async Task<DashboardSummaryDto> GetSummaryAsync(Guid? ownerId, Guid? deviceId = null, CancellationToken cancellationToken = default)
        {
            var allDevices = (ownerId.HasValue && ownerId.Value != Guid.Empty)
                ? await _deviceRepository.GetByOwnerIdAsync(ownerId.Value, cancellationToken)
                : await _deviceRepository.GetAllAsync(cancellationToken);

            var totalDevices = allDevices.Count;
            var onlineDevices = allDevices.Count(d => d.IsOnline);
            var offlineDevices = totalDevices - onlineDevices;

            // Nếu người dùng chọn đích danh 1 thiết bị, chỉ lấy dữ liệu của thiết bị đó
            var targetDevices = deviceId.HasValue && deviceId.Value != Guid.Empty
                ? allDevices.Where(d => d.Id == deviceId.Value).ToList()
                : allDevices;

            var deviceIds = targetDevices.Select(d => d.Id).ToArray();

            // 1. Kiểm tra thiết bị đang tưới
            var activeLogs = await _irrigationLogRepository
                .GetCurrentInProgressByDeviceIdsAsync(deviceIds, cancellationToken);
            var activeIrrigatingCount = activeLogs.Select(log => log.DeviceId).Distinct().Count();
            var recentLogs = (await _irrigationLogRepository
                    .GetRecentByDeviceIdsAsync(deviceIds, 5, cancellationToken))
                .Select(l => new IrrigationLogDto
                {
                    Id = l.Id,
                    DeviceId = l.DeviceId,
                    Mode = l.Mode,
                    Status = l.Status,
                    SoilMoistureBefore = l.SoilMoistureBefore,
                    SoilMoistureAfter = l.SoilMoistureAfter,
                    WaterAmountMl = l.WaterAmountMl,
                    StartedAtUtc = l.StartedAtUtc,
                    CompletedAtUtc = l.CompletedAtUtc,
                    DurationSeconds = l.DurationSeconds,
                    Note = l.Note
                })
                .ToList();

            // Top 5 phiên tưới mới nhất
            var topRecentLogs = recentLogs
                .OrderByDescending(l => l.StartedAtUtc)
                .Take(5)
                .ToList();

            // 2. Tổng quan cảm biến (Tính trung bình chỉ số mới nhất từ các thiết bị)
            var soilMoistureList = new List<decimal>();
            var airTempList = new List<decimal>();
            var airHumList = new List<decimal>();
            var waterTempList = new List<decimal>();
            var waterLevelList = new List<decimal>();

            var latestReadings = await _sensorReadingRepository
                .GetLatestByDeviceIdsAsync(deviceIds, 10, cancellationToken);

            foreach (var deviceReadings in latestReadings.GroupBy(reading => reading.DeviceId))
            {
                var latestSoil = deviceReadings.FirstOrDefault(r => r.SensorType == SensorType.SoilMoisture);
                var latestAirTemp = deviceReadings.FirstOrDefault(r => r.SensorType == SensorType.AirTemperature);
                var latestAirHum = deviceReadings.FirstOrDefault(r => r.SensorType == SensorType.AirHumidity);
                var latestWaterTemp = deviceReadings.FirstOrDefault(r => r.SensorType == SensorType.WaterTemperature);
                var latestWaterLevel = deviceReadings.FirstOrDefault(r => r.SensorType == SensorType.WaterLevel);

                if (latestSoil != null) soilMoistureList.Add(latestSoil.Value);
                if (latestAirTemp != null) airTempList.Add(latestAirTemp.Value);
                if (latestAirHum != null) airHumList.Add(latestAirHum.Value);
                if (latestWaterTemp != null) waterTempList.Add(latestWaterTemp.Value);
                if (latestWaterLevel != null) waterLevelList.Add(latestWaterLevel.Value);
            }

            var sensorsOverview = new SensorOverviewDto
            {
                AverageSoilMoisture = soilMoistureList.Count > 0 ? Math.Round(soilMoistureList.Average(), 1) : null,
                AverageAirTemperature = airTempList.Count > 0 ? Math.Round(airTempList.Average(), 1) : null,
                AverageAirHumidity = airHumList.Count > 0 ? Math.Round(airHumList.Average(), 1) : null,
                AverageWaterTemperature = waterTempList.Count > 0 ? Math.Round(waterTempList.Average(), 1) : null,
                AverageWaterLevel = waterLevelList.Count > 0 ? Math.Round(waterLevelList.Average(), 1) : null
            };

            // 3. Top 5 cảnh báo chưa xử lý
            var allUnresolvedAlerts = await _alertRepository.GetUnresolvedAlertsAsync(cancellationToken);
            var filteredAlerts = allUnresolvedAlerts
                .Where(a => deviceIds.Contains(a.DeviceId))
                .OrderByDescending(a => a.CreatedAtUtc)
                .Take(5)
                .Select(a => new AlertDto
                {
                    Id = a.Id,
                    DeviceId = a.DeviceId,
                    AlertCode = a.AlertCode,
                    Title = a.Title,
                    Message = a.Message,
                    Severity = a.Severity,
                    IsResolved = a.IsResolved,
                    CreatedAtUtc = a.CreatedAtUtc,
                    ResolvedAtUtc = a.ResolvedAtUtc
                })
                .ToList();

            return new DashboardSummaryDto
            {
                Devices = new DeviceOverviewDto
                {
                    TotalDevices = totalDevices,
                    OnlineDevices = onlineDevices,
                    OfflineDevices = offlineDevices,
                    ActiveIrrigatingDevices = activeIrrigatingCount
                },
                Sensors = sensorsOverview,
                IsAnyPumpRunning = activeIrrigatingCount > 0,
                RecentAlerts = filteredAlerts,
                RecentIrrigationLogs = topRecentLogs
            };
        }
    }
}

