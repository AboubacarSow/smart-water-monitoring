# Edge AI Flow Anomaly Model (ESP32 Isolation Forest)

This directory contains the offline training and C++17 export pipeline for the
on-device Isolation Forest model running directly on the ESP32.

## How It Works

- **Algorithm**: Exact Isolation Forest (Liu, Ting & Zhou, 2008) implemented in
  pure Python standard library (zero external dependencies) and exported to
  flat `constexpr` C++17 lookup tables (`IsolationForestModelData.h`).
- **Role**: Advisory anomaly detection on water flow measurements. When an
  anomaly is confirmed on the ESP32, it publishes a `LeakDetected` MQTT event
  with `source: "AnomalyDetection"` **without** closing or locking out the
  solenoid valve (physical rain/leak sensor events continue to handle local
  automatic shutoff with `source: "PhysicalSensor"`).
- **Window & Features** (30-second sliding window at 1 Hz):
  1. `meanFlow` (L/min)
  2. `maxFlow` (L/min)
  3. `minFlow` (L/min)
  4. `stdFlow` (L/min)
  5. `continuousFlowRatio` (longest consecutive run `> 0.10 L/min` / 30)
  6. `flowDelta` (`|mean(last 10s) - mean(first 10s)|`)

## Training & Exporting

Run from the repository root:

```bash
python3 tools/ai_model/train_isolation_forest.py
```

To retrain on real normal flow data exported from PostgreSQL (`flowRateLitersPerMinute` column at 1 Hz):

```bash
python3 tools/ai_model/train_isolation_forest.py --input-csv path/to/normal_flow.csv
```

This regenerates `firmware/lib/Domain/src/IsolationForestModelData.h`, which can
immediately be tested natively (`pio test -e native`) and flashed to the ESP32
(`pio run --target upload`).

## Known Limitations

- The default training and validation datasets are simulated/synthetic rather
  than measurements collected through experimental testing. Real-world
  normal-flow readings can be supplied with `--input-csv`, but the validation
  scenarios remain synthetic.
- The model implementation is a compact custom Python script that exports
  `constexpr` C++17 data. It does not have the structure of a complete machine
  learning project: there is no managed dataset pipeline, experiment tracking,
  cross-validation, or independent test/evaluation framework.
- The model should therefore be treated as an advisory prototype, not a
  validated leak-detection system.
