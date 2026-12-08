# Phase 7 Architecture and Logical ERD

This document records the software architecture demonstrated by the Phase 7 isolated runtime. It is not a wiring diagram. Physical ESP32-CAM and actuator paths are not verified.

## Architecture

```mermaid
flowchart LR
  ESP[ESP32 telemetry node\nDHT11 + float switch] -->|MQTT TLS 8883\nQoS 1, telemetry topic| Broker[EMQX Cloud]
  Broker -->|subscribe telemetry| MQTT[ASP.NET Core MQTT handler]
  MQTT --> Validate[Contract validation\nDeviceCode + MessageId + UTC]
  Validate --> SQL[(SQL Server LocalDB\nPhase 6 disposable clone)]
  SQL --> API[REST APIs]
  SQL --> SignalR[SignalR hub]
  API --> WEB[React / TypeScript dashboard]
  SignalR --> WEB
  WEB -->|history CSV| API
  WEB -->|user-selected Screen Capture\nTEST ONLY| Capture[Snapshot API]
  Capture --> Store[Private D: snapshot storage]
  Capture --> SQL
  Irrigation[Automatic evaluator] -->|dry-run only| SQL
  Irrigation -. Command creation disabled .-> Queue[DeviceCommands]
  Queue -. Dispatch disabled .-> Broker
```

## Logical ERD

```mermaid
erDiagram
  APP_USERS ||--o{ DEVICES : owns
  DEVICES ||--o{ SENSOR_READINGS : records
  DEVICES ||--o{ SENSOR_READING_AGGREGATES : summarizes
  DEVICES ||--o{ ALERTS : raises
  DEVICES ||--o{ IRRIGATION_RULES : configures
  DEVICES ||--o{ IRRIGATION_LOGS : records
  DEVICES ||--o{ IRRIGATION_EVALUATION_HISTORY : evaluates
  IRRIGATION_RULES ||--o{ IRRIGATION_EVALUATION_HISTORY : has
  DEVICES ||--o{ DEVICE_COMMANDS : queues
  DEVICES ||--o{ CAMERAS : associates
  CAMERAS ||--o{ CAMERA_SNAPSHOTS : captures
  APP_USERS {
    string Id PK
    string Email
  }
  DEVICES {
    guid Id PK
    string DeviceCode UK
    string OwnerId FK
    bool IsActive
    datetime LastSeenAtUtc
  }
  SENSOR_READINGS {
    guid Id PK
    guid DeviceId FK
    string SensorType
    decimal Value
    string Unit
    guid MessageId
    datetime RecordedAtUtc
  }
  ALERTS {
    guid Id PK
    guid DeviceId FK
    string Status
    datetime CreatedAtUtc
    datetime ResolvedAtUtc
  }
  IRRIGATION_EVALUATION_HISTORY {
    guid Id PK
    guid DeviceId FK
    guid RuleId FK
    bool IsDryRun
    bool CommandCreated
    datetime EvaluatedAtUtc
  }
  DEVICE_COMMANDS {
    guid Id PK
    guid DeviceId FK
    string Status
    datetime ExpiresAtUtc
    string DispatchLeaseOwnerId
    datetime DispatchLeaseUntilUtc
  }
  CAMERAS {
    guid Id PK
    guid DeviceId FK
    string Provider
    string ConnectionStatus
  }
  CAMERA_SNAPSHOTS {
    guid Id PK
    guid CameraId FK
    string CaptureSource
    string StorageFileName
    datetime CapturedAtUtc
  }
```

The database clone used for the demonstration has 12 EF migration records. The live development database was not changed in Phase 7. This is a logical model; exact columns and constraints remain defined by the EF migrations and model snapshot.
