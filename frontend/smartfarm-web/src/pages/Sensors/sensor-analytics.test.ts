import { describe, expect, it } from 'vitest';
import { SensorType, type SensorAggregateDto, type SensorHistoryDto } from '../../types/sensor';
import { filterSoilMoistureSeries, getSeriesStats, mapAggregatesToSeries, mapHistoryToSeries, toSensorCsv, type SensorSeries } from './sensor-analytics';
import { resolveSoilMoistureCalibrationPolicy } from '../../config/soil-moisture-calibration';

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

  it('exports exact CSV header, UTC timestamp and numeric values without locale conversion', () => {
    const series: SensorSeries = {
      deviceId: 'd1', sensorType: SensorType.AirTemperature, unit: '°C', source: 'raw',
      points: [{
        timestampUtc: '2026-12-05T12:34:56.000Z', value: 24.5,
        minValue: 24.5, maxValue: 24.5, sampleCount: 1,
      }],
    };

    expect(toSensorCsv(series)).toBe(
      '\uFEFFtimestampUtc,value,minValue,maxValue,sampleCount,unit\r\n' +
      '2026-12-05T12:34:56.000Z,24.5,24.5,24.5,1,°C',
    );
  });

  it('exports WaterLevel as binary 0/100 state values', () => {
    const series = mapHistoryToSeries({
      deviceId: 'd1', sensorType: SensorType.WaterLevel, sensorTypeName: 'WaterLevel', unit: 'state',
      dataPoints: [
        { value: 0, timestampUtc: '2026-12-05T12:00:00Z' },
        { value: 100, timestampUtc: '2026-12-05T12:01:00Z' },
      ],
    });

    const csv = toSensorCsv(series);
    expect(csv).toContain('2026-12-05T12:00:00Z,0,0,0,1,state');
    expect(csv).toContain('2026-12-05T12:01:00Z,100,100,100,1,state');
  });

  it('filters soil history, statistics and CSV to samples with post-calibration provenance', () => {
    const policy = resolveSoilMoistureCalibrationPolicy('true', '2026-12-01T12:00:00Z');
    const raw = mapHistoryToSeries({
      deviceId: 'd1', sensorType: SensorType.SoilMoisture, sensorTypeName: 'SoilMoisture', unit: '%',
      dataPoints: [
        { value: 0, timestampUtc: '2026-12-01T11:59:00Z' },
        { value: 36, timestampUtc: '2026-12-01T12:01:00Z' },
        { value: 52, timestampUtc: '2026-12-01T13:00:00Z' },
      ],
    });
    const series = filterSoilMoistureSeries(raw, policy);
    expect(series.points.map((point) => point.value)).toEqual([36, 52]);
    expect(getSeriesStats(series)).toMatchObject({ sampleCount: 2, average: 44, min: 36, max: 52 });
    const csv = toSensorCsv(series);
    expect(csv).not.toContain('2026-12-01T11:59:00Z');
    expect(csv).toContain('2026-12-01T12:01:00Z,36');
    expect(csv).toContain('2026-12-01T13:00:00Z,52');
    expect(csv).toContain('calibrationEffectiveAtUtc');
    expect(csv).toContain('2026-12-01T12:00:00.000Z');
  });

  it('hides soil history and CSV when calibration is absent or invalid', () => {
    const raw = mapHistoryToSeries({
      deviceId: 'd1', sensorType: SensorType.SoilMoisture, sensorTypeName: 'SoilMoisture', unit: '%',
      dataPoints: [{ value: 0, timestampUtc: '2026-12-01T12:00:00Z' }],
    });
    const unavailable = filterSoilMoistureSeries(raw, resolveSoilMoistureCalibrationPolicy('true', 'bad-date'));
    expect(unavailable.points).toEqual([]);
    expect(toSensorCsv(unavailable)).not.toContain('2026-12-01T12:00:00Z');
    expect(toSensorCsv(raw)).not.toContain('2026-12-01T12:00:00Z');
  });

  it('excludes hourly soil buckets before the calibration effective hour', () => {
    const hourly = mapAggregatesToSeries('d1', SensorType.SoilMoisture, [
      { id: 'old', deviceId: 'd1', sensorType: SensorType.SoilMoisture, sensorTypeName: 'SoilMoisture', hourBucket: '2026-12-01T11:00:00Z', avgValue: 10, minValue: 5, maxValue: 15, sampleCount: 4, unit: '%', aggregatedAtUtc: '2026-12-01T12:00:00Z' },
      { id: 'new', deviceId: 'd1', sensorType: SensorType.SoilMoisture, sensorTypeName: 'SoilMoisture', hourBucket: '2026-12-01T12:00:00Z', avgValue: 40, minValue: 30, maxValue: 50, sampleCount: 4, unit: '%', aggregatedAtUtc: '2026-12-01T13:00:00Z' },
    ]);
    const filtered = filterSoilMoistureSeries(hourly, resolveSoilMoistureCalibrationPolicy('true', '2026-12-01T12:30:00Z'));
    expect(filtered.points).toEqual([]);
  });
});
