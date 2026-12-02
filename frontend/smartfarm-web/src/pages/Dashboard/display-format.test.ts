import { describe, expect, it } from 'vitest';
import { formatSensorReading, formatSoilMoistureReading, formatWaterLevel } from './display-format';

describe('dashboard sensor display states', () => {
  it('distinguishes a sensor that is not integrated from a missing sample', () => {
    expect(formatSensorReading(null, '%', false)).toBe('Chưa tích hợp');
    expect(formatSensorReading(null, '%')).toBe('Chưa có dữ liệu');
  });

  it('formats present numeric readings with their units', () => {
    expect(formatSensorReading(23.14, '°C')).toBe('23.1 °C');
  });

  it('distinguishes uncalibrated soil from a calibrated sensor without data', () => {
    expect(formatSoilMoistureReading(45, false)).toBe('Chưa hiệu chuẩn');
    expect(formatSoilMoistureReading(null, true)).toBe('Chưa có dữ liệu');
    expect(formatSoilMoistureReading(45.26, true)).toBe('45.3 %');
  });

  it('renders the float switch as two states instead of a continuous percentage', () => {
    expect(formatWaterLevel(0)).toBe('Thiếu nước');
    expect(formatWaterLevel(100)).toBe('Đủ nước');
    expect(formatWaterLevel(null)).toBe('Chưa có dữ liệu');
    expect(formatWaterLevel(50)).toBe('Trạng thái phao không hợp lệ');
  });
});
