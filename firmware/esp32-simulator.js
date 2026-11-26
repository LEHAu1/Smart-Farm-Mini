// ESP32 Smart Farm Simulator
// Mô phỏng thiết bị ESP32 phần cứng gửi dữ liệu lên MQTT broker liên tục

const mqtt = require('mqtt');
const crypto = require('crypto');

const BROKER_URL = 'mqtt://broker.emqx.io:1883';
const DEVICE_CODE = 'FARM-ESP32-001';
const TELEMETRY_TOPIC = `smartfarm/device/${DEVICE_CODE}/telemetry`;
const COMMAND_TOPIC = `smartfarm/device/${DEVICE_CODE}/command`;
const ACK_TOPIC = `smartfarm/device/${DEVICE_CODE}/acknowledgement`;

console.log(`[ESP32 Simulator] Đang kết nối tới ${BROKER_URL}...`);

const client = mqtt.connect(BROKER_URL, {
    clientId: `SIMULATOR-${DEVICE_CODE}-${Math.floor(Math.random() * 10000)}`,
    clean: true,
    connectTimeout: 10000,
    keepalive: 60
});

client.on('connect', () => {
    console.log(`[ESP32 Simulator] ✅ ĐÃ KẾT NỐI BROKER THÀNH CÔNG!`);
    console.log(`[ESP32 Simulator] Đăng ký lắng nghe lệnh tại: ${COMMAND_TOPIC}`);
    
    client.subscribe(COMMAND_TOPIC, (err) => {
        if (err) console.error('[ESP32 Simulator] Lỗi subscribe:', err);
    });

    // Bắt đầu gửi telemetry ngay khi kết nối
    sendAllSensors();

    // Lặp lại tự động mỗi 30 giây (giúp thiết bị luôn Online)
    setInterval(() => {
        sendAllSensors();
    }, 30000);
});

// Xử lý khi nhận được lệnh điều khiển từ Web (ví dụ lệnh tưới nước)
client.on('message', (topic, message) => {
    if (topic === COMMAND_TOPIC) {
        try {
            const command = JSON.parse(message.toString());
            console.log(`\n[ESP32 Simulator] 📥 NHẬN ĐƯỢC LỆNH TỪ WEB:`, command);

            // Gửi xác nhận (Ack) về cho Backend
            const ack = {
                commandId: command.commandId || command.id,
                status: 'Succeeded',
                errorMessage: null
            };

            setTimeout(() => {
                client.publish(ACK_TOPIC, JSON.stringify(ack), { qos: 1 });
                console.log(`[ESP32 Simulator] 📤 Đã phản hồi ACK hoàn thành lệnh:`, ack);
            }, 1500);

        } catch (e) {
            console.error('[ESP32 Simulator] Lỗi parse command:', e);
        }
    }
});

function sendSensor(sensorType, value, unit) {
    const payload = {
        messageId: crypto.randomUUID(),
        sensorType: sensorType,
        value: parseFloat(value.toFixed(1)),
        unit: unit,
        recordedAtUtc: new Date().toISOString()
    };

    client.publish(TELEMETRY_TOPIC, JSON.stringify(payload), { qos: 1 });
    console.log(`[ESP32 -> Web] ${sensorType}: ${payload.value} ${unit}`);
}

function sendAllSensors() {
    console.log(`\n--- [${new Date().toLocaleTimeString()}] Bắn dữ liệu cảm biến định kỳ (Heartbeat) ---`);
    // Tạo chút dao động ngẫu nhiên cho chân thực
    const soil = 65 + (Math.random() * 8 - 4);      // ~61 - 69%
    const airTemp = 28 + (Math.random() * 4 - 2);   // ~26 - 30°C
    const airHum = 75 + (Math.random() * 6 - 3);    // ~72 - 78%
    const waterTemp = 24 + (Math.random() * 2 - 1); // ~23 - 25°C
    const waterLevel = 84 + (Math.random() * 2 - 1);// ~83 - 85%

    sendSensor('SoilMoisture', soil, '%');
    sendSensor('AirTemperature', airTemp, '°C');
    sendSensor('AirHumidity', airHum, '%');
    sendSensor('WaterTemperature', waterTemp, '°C');
    sendSensor('WaterLevel', waterLevel, '%');
}

client.on('error', (err) => {
    console.error('[ESP32 Simulator] Lỗi:', err);
});
