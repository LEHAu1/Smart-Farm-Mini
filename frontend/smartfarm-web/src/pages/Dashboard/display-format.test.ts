import { describe, expect, it } from 'vitest';
import { formatSensorReading, formatSoilMoistureReading, formatWaterLevel } from './display-format';
import { resolveSoilMoistureCalibrationPolicy } from '../../config/soil-moisture-calibration';

describe('dashboard sensor display states', () => {
  it('distinguishes a sensor that is not integrated from a missing sample', () => {
    expect(formatSensorReading(null, '%', false)).toBe('Chưa tích hợp');
    expect(formatSensorReading(null, '%')).toBe('Chưa có dữ liệu');
  });

  it('formats present numeric readings with their units', () => {
    expect(formatSensorReading(23.14, '°C')).toBe('23.1 °C');
  });

  it('distinguishes uncalibrated soil from a calibrated sensor without data', () => {
    const unavailable = resolveSoilMoistureCalibrationPolicy('false', '2026-12-01T00:00:00Z');
    const calibrated = resolveSoilMoistureCalibrationPolicy('true', '2026-12-01T00:00:00Z');
    expect(formatSoilMoistureReading(0, unavailable, '2026-12-02T00:00:00Z')).toBe('Chưa hiệu chuẩn');
    expect(formatSoilMoistureReading(null, calibrated, '2026-12-02T00:00:00Z')).toBe('Chưa có dữ liệu');
    expect(formatSoilMoistureReading(45.26, calibrated)).toBe('Chưa có dữ liệu');
    expect(formatSoilMoistureReading(45.26, calibrated, '2026-12-02T00:00:00Z')).toBe('45.3 %');
    expect(formatSoilMoistureReading(45.26, calibrated, '2026-11-30T23:59:59Z')).toBe('Chưa có dữ liệu');
  });

  it('renders the float switch as two states instead of a continuous percentage', () => {
    expect(formatWaterLevel(0)).toBe('Thiếu nước');
    expect(formatWaterLevel(100)).toBe('Đủ nước');
    expect(formatWaterLevel(null)).toBe('Chưa có dữ liệu');
    expect(formatWaterLevel(50)).toBe('Trạng thái phao không hợp lệ');
  });
});
