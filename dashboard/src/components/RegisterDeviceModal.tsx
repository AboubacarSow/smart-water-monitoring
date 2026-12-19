import { useEffect, useState } from "react";
import { Plus, Trash2, X } from "lucide-react";
import { deviceApi, type RegisterDeviceResult } from "../api/deviceApi";

interface Props {
  onClose: () => void;
  onRegistered: (result: RegisterDeviceResult) => void;
}

interface ZoneDraft {
  key: number;
  hardwareZoneId: string;
  name: string;
}

export default function RegisterDeviceModal({ onClose, onRegistered }: Props) {
  const [hardwareId, setHardwareId] = useState("");
  const [name, setName] = useState("");
  const [firmwareVersion, setFirmwareVersion] = useState("1.0.0");
  const [zones, setZones] = useState<ZoneDraft[]>([
    { key: 1, hardwareZoneId: "zone-1", name: "Zone 1" },
  ]);
  const [nextKey, setNextKey] = useState(2);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape" && !submitting) {
        onClose();
      }
    };

    window.addEventListener("keydown", handleKeyDown);
    return () => {
      window.removeEventListener("keydown", handleKeyDown);
    };
  }, [onClose, submitting]);

  function addZone() {
    const nextIndex = zones.length + 1;
    setZones((current) => [
      ...current,
      {
        key: nextKey,
        hardwareZoneId: `zone-${nextIndex}`,
        name: `Zone ${nextIndex}`,
      },
    ]);
    setNextKey((k) => k + 1);
  }

  function removeZone(key: number) {
    setZones((current) => current.filter((item) => item.key !== key));
  }

  function updateZone(
    key: number,
    field: "hardwareZoneId" | "name",
    value: string,
  ) {
    setZones((current) =>
      current.map((item) =>
        item.key === key ? { ...item, [field]: value } : item,
      ),
    );
  }

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);

    const trimmedHardwareId = hardwareId.trim();
    const trimmedName = name.trim();
    const trimmedFirmware = firmwareVersion.trim();

    if (!trimmedHardwareId) {
      setError("Device hardware ID is required.");
      return;
    }

    if (!trimmedName) {
      setError("Device name is required.");
      return;
    }

    const preparedZones = zones.map((zone) => ({
      hardwareZoneId: zone.hardwareZoneId.trim(),
      name: zone.name.trim(),
    }));

    if (preparedZones.some((z) => !z.hardwareZoneId || !z.name)) {
      setError("Each zone must have both a hardware ID and a name.");
      return;
    }

    const uniqueIds = new Set(preparedZones.map((z) => z.hardwareZoneId));
    if (uniqueIds.size !== preparedZones.length) {
      setError("Zone hardware IDs must be unique.");
      return;
    }

    setSubmitting(true);
    try {
      const result = await deviceApi.registerDevice({
        hardwareId: trimmedHardwareId,
        name: trimmedName,
        firmwareVersion: trimmedFirmware || null,
        zones: preparedZones,
      });
      onRegistered(result);
    } catch (err) {
      console.error("Device registration failed:", err);
      setError(
        "Unable to register device. Check that the backend API is running and inputs are valid.",
      );
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div
      className="modal-overlay"
      onClick={() => {
        if (!submitting) onClose();
      }}
    >
      <section
        className="valve-details-modal register-device-modal"
        role="dialog"
        aria-modal="true"
        aria-labelledby="register-device-title"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="modal-header">
          <div>
            <h2 id="register-device-title">Register device</h2>
            <p>Add or update an ESP32 controller and its monitored zones</p>
          </div>
          <button
            type="button"
            className="modal-close-button"
            onClick={onClose}
            disabled={submitting}
            aria-label="Close registration modal"
          >
            <X size={18} />
          </button>
        </div>

        <form className="modal-form" onSubmit={(e) => void handleSubmit(e)}>
          {error && (
            <div className="error-banner modal-error-banner" role="alert">
              {error}
            </div>
          )}

          <div className="form-grid">
            <label className="form-field">
              <span>Hardware ID *</span>
              <input
                type="text"
                value={hardwareId}
                onChange={(e) => setHardwareId(e.target.value)}
                placeholder="ESP32-DEVICE-001"
                maxLength={100}
                required
                disabled={submitting}
              />
            </label>

            <label className="form-field">
              <span>Device name *</span>
              <input
                type="text"
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="Smart Water Controller"
                maxLength={150}
                required
                disabled={submitting}
              />
            </label>
          </div>

          <label className="form-field">
            <span>Firmware version</span>
            <input
              type="text"
              value={firmwareVersion}
              onChange={(e) => setFirmwareVersion(e.target.value)}
              placeholder="1.0.0"
              maxLength={50}
              disabled={submitting}
            />
          </label>

          <div className="form-zones-section">
            <div className="form-zones-header">
              <span>Zones ({zones.length})</span>
              <button
                type="button"
                className="ghost-link-button"
                onClick={addZone}
                disabled={submitting}
              >
                <Plus size={14} />
                <span>Add zone</span>
              </button>
            </div>

            <div className="form-zones-list">
              {zones.map((zone) => (
                <div className="form-zone-row" key={zone.key}>
                  <input
                    type="text"
                    value={zone.hardwareZoneId}
                    onChange={(e) =>
                      updateZone(zone.key, "hardwareZoneId", e.target.value)
                    }
                    placeholder="zone-1"
                    aria-label="Zone hardware ID"
                    maxLength={100}
                    required
                    disabled={submitting}
                  />
                  <input
                    type="text"
                    value={zone.name}
                    onChange={(e) =>
                      updateZone(zone.key, "name", e.target.value)
                    }
                    placeholder="Main Line"
                    aria-label="Zone name"
                    maxLength={150}
                    required
                    disabled={submitting}
                  />
                  {zones.length > 1 && (
                    <button
                      type="button"
                      className="zone-remove-button"
                      onClick={() => removeZone(zone.key)}
                      disabled={submitting}
                      aria-label="Remove zone"
                      title="Remove zone"
                    >
                      <Trash2 size={15} />
                    </button>
                  )}
                </div>
              ))}
            </div>
          </div>

          <div className="modal-form-actions">
            <button
              type="button"
              className="refresh-button"
              onClick={onClose}
              disabled={submitting}
            >
              Cancel
            </button>
            <button
              type="submit"
              className="primary-action-button"
              disabled={submitting}
            >
              {submitting ? "Registering..." : "Register device"}
            </button>
          </div>
        </form>
      </section>
    </div>
  );
}
