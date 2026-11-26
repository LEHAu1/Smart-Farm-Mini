/*
Lucian UX/UI Prompt #169 · MIT License (c) 2026 Seokwoooo · https://lucianlabs.dev/uxui-prompt/#169
Adapted for SmartFarm Mini (Theme: White surface & Green Primary)
*/

import React, { useState } from 'react';
import styles from './SmartFarmSchemaMap.module.css';

interface SchemaTable {
  name: string;
  className: string;
  pk: string;
  fks: string[];
  description: string;
}

const TABLES: SchemaTable[] = [
  {
    name: 'Devices',
    className: styles.devices,
    pk: 'Id · PK',
    fks: ['UserId · FK'],
    description: 'Thiết bị ESP32 trung tâm, quản lý mã thiết bị, trạng thái kết nối và telemetry.',
  },
  {
    name: 'SensorReadings',
    className: styles.readings,
    pk: 'Id · PK',
    fks: ['DeviceId · FK'],
    description: 'Bản ghi chuỗi thời gian: độ ẩm đất, nhiệt độ DHT22, DS18B20 và mức nước.',
  },
  {
    name: 'IrrigationRules',
    className: styles.rules,
    pk: 'Id · PK',
    fks: ['DeviceId · FK'],
    description: 'Quy tắc kích hoạt máy bơm tự động dựa trên ngưỡng độ ẩm an toàn.',
  },
  {
    name: 'IrrigationLogs',
    className: styles.logs,
    pk: 'Id · PK',
    fks: ['DeviceId · FK', 'RuleId · FK'],
    description: 'Nhật ký bật/tắt bơm, thời lượng tưới thực tế và nguyên nhân dừng.',
  },
  {
    name: 'Alerts',
    className: styles.alerts,
    pk: 'Id · PK',
    fks: ['DeviceId · FK'],
    description: 'Cảnh báo sự cố: cạn nước bồn, cảm biến offline, brownout nguồn điện.',
  },
];

export const SmartFarmSchemaMap: React.FC = () => {
  const [selectedIdx, setSelectedIdx] = useState<number>(-1);

  const handleSelect = (idx: number) => {
    setSelectedIdx((prev) => (prev === idx ? -1 : idx));
  };

  const statusText =
    selectedIdx < 0
      ? 'Nhấn vào một bảng cơ sở dữ liệu để xem liên kết Foreign Key (Khóa ngoại) và quan hệ 1:N.'
      : `${TABLES[selectedIdx].name}: ${TABLES[selectedIdx].description}`;

  return (
    <div className={styles.u169}>
      <div className={styles.header}>
        <div className={styles.titleWrap}>
          <span className={styles.badge}>Sơ đồ CSDL IoT</span>
          <h4 className={styles.title}>Mô hình Quan hệ Dữ liệu (Schema Map)</h4>
        </div>
        <small className={styles.hint}>Quan hệ 1:N với khóa chính và khóa ngoại</small>
      </div>

      <div className={styles.schema}>
        <svg viewBox="0 0 360 220" aria-hidden="true">
          {/* Link: Devices -> SensorReadings */}
          <path
            d="M 115 55 H 175 V 45 H 225"
            className={`${styles.path} ${selectedIdx === 0 || selectedIdx === 1 ? styles.active : ''}`}
          />
          {/* Link: Devices -> IrrigationRules */}
          <path
            d="M 115 75 H 160 V 110 H 225"
            className={`${styles.path} ${selectedIdx === 0 || selectedIdx === 2 ? styles.active : ''}`}
          />
          {/* Link: Devices -> Alerts */}
          <path
            d="M 115 95 H 160 V 175 H 225"
            className={`${styles.path} ${selectedIdx === 0 || selectedIdx === 4 ? styles.active : ''}`}
          />
          {/* Link: Devices & Rules -> IrrigationLogs */}
          <path
            d="M 60 115 V 150 H 100"
            className={`${styles.path} ${selectedIdx === 0 || selectedIdx === 3 ? styles.active : ''}`}
          />
        </svg>

        {TABLES.map((table, idx) => (
          <button
            key={table.name}
            type="button"
            className={`${styles.table} ${table.className}`}
            aria-pressed={selectedIdx === idx}
            onClick={() => handleSelect(idx)}
          >
            <b>{table.name}</b>
            <small>{table.pk}</small>
            {table.fks.map((fk) => (
              <small key={fk}>{fk}</small>
            ))}
          </button>
        ))}
      </div>

      <div className={styles.status} aria-live="polite">
        <b>Trạng thái: </b>
        <span>{statusText}</span>
      </div>
    </div>
  );
};
