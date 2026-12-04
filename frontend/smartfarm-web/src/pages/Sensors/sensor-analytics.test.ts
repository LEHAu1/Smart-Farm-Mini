import { describe, expect, it } from 'vitest';
import { SensorType, type SensorAggregateDto, type SensorHistoryDto } from '../../types/sensor';
import { getSeriesStats, mapAggregatesToSeries, mapHistoryToSeries, toSensorCsv } from './sensor-analytics';

describe('sensor analytics mapping', () => {
  it('sorts raw readings and computes count, average, minimum, and maximum', () => {
    const history: SensorHistoryDto = {
      deviceId: 'd1', sensorType: SensorType.SoilMoisture, sensorTypeName: 'SoilMoisture', unit: '%',
      dataPoints: [
        { value: 80, timestampUtc: '2026-12-01T02:00:00Z' },
        { value: 20, timestampUtc: '2026-12-01T01:00:00Z' },
      ],
    };
    const series = mapHistoryToSeries(history);
    expect(series.points.map((point) => point.value)).toEqual([20, 80]);
    expect(getSeriesStats(series)).toMatchObject({ sampleCount: 2, average: 50, min: 20, max: 80 });
  });

  it('weights hourly aggregates by sample count', () => {
    const aggregates: SensorAggregateDto[] = [
      { id: 'a', deviceId: 'd1', sensorType: SensorType.AirHumidity, sensorTypeName: 'AirHumidity', hourBucket: '2026-12-01T01:00:00Z', avgValue: 10, minValue: 5, maxValue: 15, sampleCount: 1, unit: '%', aggregatedAtUtc: '2026-12-01T02:00:00Z' },
      { id: 'b', deviceId: 'd1', sensorType: SensorType.AirHumidity, sensorTypeName: 'AirHumidity', hourBucket: '2026-12-01T02:00:00Z', avgValue: 30, minValue: 20, maxValue: 40, sampleCount: 3, unit: '%', aggregatedAtUtc: '2026-12-01T03:00:00Z' },
    ];
    const stats = getSeriesStats(mapAggregatesToSeries('d1', SensorType.AirHumidity, aggregates));
    expect(stats.average).toBe(25);
    expect(stats).toMatchObject({ sampleCount: 4, min: 5, max: 40 });
  });

  it('does not turn binary water history into a percentage or average a mixed hour', () => {
    const aggregates: SensorAggregateDto[] = [
      { id: 'a', deviceId: 'd1', sensorType: SensorType.WaterLevel, sensorTypeName: 'WaterLevel', hourBucket: '2026-12-01T01:00:00Z', avgValue: null, minValue: 0, maxValue: 100, sampleCount: 4, unit: 'state', aggregatedAtUtc: '2026-12-01T02:00:00Z' },
      { id: 'b', deviceId: 'd1', sensorType: SensorType.WaterLevel, sensorTypeName: 'WaterLevel', hourBucket: '2026-12-01T02:00:00Z', avgValue: 100, minValue: 100, maxValue: 100, sampleCount: 2, unit: 'state', aggregatedAtUtc: '2026-12-01T03:00:00Z' },
    ];
    const series = mapAggregatesToSeries('d1', SensorType.WaterLevel, aggregates);
    expect(series.points.map((point) => point.value)).toEqual([null, 100]);
    expect(getSeriesStats(series)).toMatchObject({ average: null, min: null, max: null, hasMixedWaterIntervals: true, hasWater: true, hasLowWater: true });
  });

  it('exports missing aggregate values as a CSV gap', () => {
    const series = mapAggregatesToSeries('d1', SensorType.WaterLevel, [
      { id: 'a', deviceId: 'd1', sensorType: SensorType.WaterLevel, sensorTypeName: 'WaterLevel', hourBucket: '2026-12-01T01:00:00Z', avgValue: null, minValue: 0, maxValue: 100, sampleCount: 4, unit: 'state', aggregatedAtUtc: '2026-12-01T02:00:00Z' },
    ]);
    expect(toSensorCsv(series)).toContain('2026-12-01T01:00:00Z,,0,100,4,state');
  });
});
