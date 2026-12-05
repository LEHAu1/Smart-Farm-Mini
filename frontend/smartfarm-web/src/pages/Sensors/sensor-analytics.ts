import { SensorType, type SensorAggregateDto, type SensorHistoryDto } from '../../types/sensor';
import {
  hasSoilMoistureCalibrationProvenance,
  type SoilMoistureCalibrationPolicy,
} from '../../config/soil-moisture-calibration';

export type SensorTimeRange = '1h' | '6h' | '24h' | '7d' | '30d';

export interface SensorSeriesPoint {
  timestampUtc: string;
  value: number | null;
  minValue: number;
  maxValue: number;
  sampleCount: number;
}

export interface SensorSeries {
  deviceId: string;
  sensorType: SensorType;
  unit: string;
  source: 'raw' | 'hourly';
  points: SensorSeriesPoint[];
  soilCalibrationEffectiveAtUtc?: string;
}

export interface SensorSeriesStats {
  average: number | null;
  min: number | null;
  max: number | null;
  sampleCount: number;
  hasLowWater: boolean;
  hasWater: boolean;
  hasMixedWaterIntervals: boolean;
}

export function filterSoilMoistureSeries(
  series: SensorSeries,
  policy: SoilMoistureCalibrationPolicy,
): SensorSeries {
  if (series.sensorType !== SensorType.SoilMoisture) return series;
  if (!policy.enabled || !policy.effectiveAtUtc) return { ...series, points: [] };

  return {
    ...series,
    soilCalibrationEffectiveAtUtc: policy.effectiveAtUtc,
    points: series.points.filter((point) =>
      hasSoilMoistureCalibrationProvenance(point.timestampUtc, policy)),
  };
}

export function getRangeStart(range: SensorTimeRange, to: Date): Date {
  const hours: Record<Exclude<SensorTimeRange, '7d' | '30d'>, number> = {
    '1h': 1,
    '6h': 6,
    '24h': 24,
  };
  if (range === '7d') return new Date(to.getTime() - 7 * 24 * 60 * 60 * 1000);
  if (range === '30d') return new Date(to.getTime() - 30 * 24 * 60 * 60 * 1000);
  return new Date(to.getTime() - hours[range] * 60 * 60 * 1000);
}

export function mapHistoryToSeries(history: SensorHistoryDto): SensorSeries {
  const points = history.dataPoints
    .map(({ timestampUtc, value }) => ({
      timestampUtc,
      value,
      minValue: value,
      maxValue: value,
      sampleCount: 1,
    }))
    .sort((a, b) => Date.parse(a.timestampUtc) - Date.parse(b.timestampUtc));

  return {
    deviceId: history.deviceId,
    sensorType: history.sensorType,
    unit: history.unit,
    source: 'raw',
    points,
  };
}

export function mapAggregatesToSeries(
  deviceId: string,
  sensorType: SensorType,
  aggregates: SensorAggregateDto[],
): SensorSeries {
  const points = aggregates
    .map((aggregate) => {
      const isWaterLevel = sensorType === SensorType.WaterLevel;
      const mixedWaterInterval = isWaterLevel && aggregate.minValue !== aggregate.maxValue;
      return {
        timestampUtc: aggregate.hourBucket,
        // Never average a binary float switch into a fictional tank percentage.
        value: mixedWaterInterval ? null : isWaterLevel ? aggregate.minValue : aggregate.avgValue,
        minValue: aggregate.minValue,
        maxValue: aggregate.maxValue,
        sampleCount: aggregate.sampleCount,
      };
    })
    .sort((a, b) => Date.parse(a.timestampUtc) - Date.parse(b.timestampUtc));

  return {
    deviceId,
    sensorType,
    unit: aggregates[0]?.unit ?? (sensorType === SensorType.WaterLevel ? 'state' : ''),
    source: 'hourly',
    points,
  };
}

export function getSeriesStats(series: SensorSeries): SensorSeriesStats {
  const isWaterLevel = series.sensorType === SensorType.WaterLevel;
  const observed = series.points.flatMap((point) => [point.minValue, point.maxValue]);
  const validValues = series.points.flatMap((point) => point.value === null ? [] : [point.value]);
  const sampleCount = series.points.reduce((sum, point) => sum + point.sampleCount, 0);

  if (isWaterLevel) {
    return {
      average: null,
      min: null,
      max: null,
      sampleCount,
      hasLowWater: observed.includes(0),
      hasWater: observed.includes(100),
      hasMixedWaterIntervals: series.points.some((point) => point.value === null),
    };
  }

  if (series.source === 'hourly') {
    const pointsWithAverage = series.points.filter((point) => point.value !== null);
    const weightedCount = pointsWithAverage.reduce((sum, point) => sum + point.sampleCount, 0);
    const weightedSum = series.points.reduce(
      (sum, point) => sum + (point.value === null ? 0 : point.value * point.sampleCount),
      0,
    );
    return {
      average: weightedCount ? weightedSum / weightedCount : null,
      min: series.points.length ? Math.min(...series.points.map((point) => point.minValue)) : null,
      max: series.points.length ? Math.max(...series.points.map((point) => point.maxValue)) : null,
      sampleCount,
      hasLowWater: false,
      hasWater: false,
      hasMixedWaterIntervals: false,
    };
  }

  return {
    average: validValues.length ? validValues.reduce((sum, value) => sum + value, 0) / validValues.length : null,
    min: validValues.length ? Math.min(...validValues) : null,
    max: validValues.length ? Math.max(...validValues) : null,
    sampleCount,
    hasLowWater: false,
    hasWater: false,
    hasMixedWaterIntervals: false,
  };
}

export function formatWaterState(value: number | null | undefined, language: 'vi' | 'en'): string {
  if (value === null || value === undefined || !Number.isFinite(value)) {
    return language === 'vi' ? 'Chưa có dữ liệu' : 'No data';
  }
  if (value === 0) return language === 'vi' ? 'Thiếu nước' : 'Low water';
  if (value === 100) return language === 'vi' ? 'Đủ nước' : 'Water available';
  return language === 'vi' ? 'Trạng thái phao không hợp lệ' : 'Invalid float-switch state';
}

function csvCell(value: string | number): string {
  const text = String(value);
  return /[",\r\n]/.test(text) ? `"${text.replaceAll('"', '""')}"` : text;
}

export function toSensorCsv(series: SensorSeries): string {
  const exportablePoints = series.sensorType === SensorType.SoilMoisture
    ? series.points.filter((point) => hasSoilMoistureCalibrationProvenance(
      point.timestampUtc,
      series.soilCalibrationEffectiveAtUtc
        ? { enabled: true, effectiveAtUtc: series.soilCalibrationEffectiveAtUtc }
        : { enabled: false, effectiveAtUtc: null },
    ))
    : series.points;
  const rows = [
    ['timestampUtc', 'value', 'minValue', 'maxValue', 'sampleCount', 'unit', ...(series.sensorType === SensorType.SoilMoisture ? ['calibrationEffectiveAtUtc'] : [])],
    ...exportablePoints.map((point) => [
      point.timestampUtc,
      point.value ?? '',
      point.minValue,
      point.maxValue,
      point.sampleCount,
      series.unit,
      ...(series.sensorType === SensorType.SoilMoisture ? [series.soilCalibrationEffectiveAtUtc ?? ''] : []),
    ]),
  ];
  return `\uFEFF${rows.map((row) => row.map(csvCell).join(',')).join('\r\n')}`;
}
