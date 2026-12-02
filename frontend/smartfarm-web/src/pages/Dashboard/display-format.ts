export function formatSensorReading(
  value: number | null | undefined,
  unit: string,
  supported = true,
): string {
  if (!supported) return 'Chưa tích hợp';
  if (value === null || value === undefined || !Number.isFinite(Number(value))) {
    return 'Chưa có dữ liệu';
  }

  return `${Number(value).toFixed(1)} ${unit}`;
}

export function formatSoilMoistureReading(
  value: number | null | undefined,
  calibrationConfigured: boolean,
): string {
  if (!calibrationConfigured) return 'Chưa hiệu chuẩn';
  return formatSensorReading(value, '%');
}

export function formatWaterLevel(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(Number(value))) {
    return 'Chưa có dữ liệu';
  }
  if (Number(value) === 0) return 'Thiếu nước';
  if (Number(value) === 100) return 'Đủ nước';
  return 'Trạng thái phao không hợp lệ';
}
