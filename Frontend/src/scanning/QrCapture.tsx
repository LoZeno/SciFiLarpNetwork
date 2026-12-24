import { useEffect, useRef, useState, type ChangeEvent } from 'react';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { focusQuietly } from '../hud/focusPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { scannerDescriptions, scannerStatusKey, type CodeField } from './codeField';
import { maskedCodeInputProps } from './maskedCodeInput';
import {
  createBrowserQrScanner,
  type CameraAvailability,
  type QrCamera,
  type QrScanner,
  type QrScanSession,
} from './qrScanner';

type CaptureState = 'idle' | 'starting' | 'scanning' | 'captured';

const cameraFailureKeys: ReadonlySet<string | null> = new Set([
  'scanner.permissionDenied',
  'scanner.noCamera',
  'scanner.cameraUnavailable',
  'scanner.secureContextRequired',
  'scanner.unsupported',
]);

function cameraErrorKey(error: unknown): string {
  if (error instanceof DOMException) {
    if (error.name === 'NotAllowedError' || error.name === 'PermissionDeniedError') {
      return 'scanner.permissionDenied';
    }

    if (error.name === 'NotFoundError' || error.name === 'DevicesNotFoundError') {
      return 'scanner.noCamera';
    }
  }

  return 'scanner.cameraUnavailable';
}

/**
 * @param codeField What its own text field is for. Only a `scannerInput` shows its text, since a QR code printed on a
 * card is no secret.
 * @param startCameraOnMount Whether the camera starts as soon as the scanner is shown, for a screen that shows the
 * scanner only after the user asked to scan.
 */
export function QrCapture({
  onScan,
  scanner,
  codeField = 'manual',
  startCameraOnMount = false,
}: {
  readonly onScan: (value: string) => void;
  readonly scanner?: QrScanner;
  readonly codeField?: CodeField;
  readonly startCameraOnMount?: boolean;
}) {
  const { t } = useLocale();
  const [scannerAdapter] = useState(() => scanner ?? createBrowserQrScanner());
  const videoRef = useRef<HTMLVideoElement>(null);
  const codeInputRef = useRef<HTMLInputElement>(null);
  const sessionRef = useRef<QrScanSession | null>(null);
  const generationRef = useRef(0);
  const decodedRef = useRef(false);
  const decodePendingRef = useRef(false);
  const [captureState, setCaptureState] = useState<CaptureState>('idle');
  const [availability, setAvailability] = useState<CameraAvailability>(() =>
    scannerAdapter.getCameraAvailability(),
  );
  const [cameras, setCameras] = useState<readonly QrCamera[]>([]);
  const [selectedCameraId, setSelectedCameraId] = useState('');
  const [manualValue, setManualValue] = useState('');
  const [statusKey, setStatusKey] = useState<string | null>(null);
  const [processingImage, setProcessingImage] = useState(false);

  function releaseCamera() {
    sessionRef.current?.stop();
    sessionRef.current = null;
    const video = videoRef.current;
    const stream = video?.srcObject as MediaStream | null;
    stream?.getTracks().forEach((track) => track.stop());
    if (video !== null) {
      video.srcObject = null;
    }
  }

  useEffect(
    () => () => {
      generationRef.current += 1;
      sessionRef.current?.stop();
      const video = videoRef.current;
      const stream = video?.srcObject as MediaStream | null;
      stream?.getTracks().forEach((track) => track.stop());
      if (video !== null) {
        video.srcObject = null;
      }
    },
    [],
  );

  function stopCamera() {
    generationRef.current += 1;
    releaseCamera();
    setCaptureState('idle');
  }

  function handleDecoded(value: string) {
    if (decodedRef.current) {
      return;
    }

    decodedRef.current = true;
    generationRef.current += 1;
    releaseCamera();
    setCaptureState('captured');
    setStatusKey('scanner.captured');
    setManualValue('');
    onScan(value);
  }

  async function startCamera(deviceId: string | undefined = undefined) {
    stopCamera();
    const generation = generationRef.current;
    decodedRef.current = false;
    setStatusKey(null);
    const currentAvailability = scannerAdapter.getCameraAvailability();
    setAvailability(currentAvailability);
    if (currentAvailability !== 'available') {
      setStatusKey(
        currentAvailability === 'insecure-context'
          ? 'scanner.secureContextRequired'
          : 'scanner.unsupported',
      );
      return;
    }

    const video = videoRef.current;
    if (video === null) {
      return;
    }

    setCaptureState('starting');
    try {
      const session = await scannerAdapter.startCamera(
        video,
        deviceId,
        (value) => {
          if (generationRef.current === generation) {
            handleDecoded(value);
          }
        },
        (error) => {
          if (generationRef.current === generation) {
            generationRef.current += 1;
            releaseCamera();
            setCaptureState('idle');
            setStatusKey(cameraErrorKey(error));
          }
        },
      );
      if (generationRef.current !== generation) {
        session.stop();
        return;
      }

      sessionRef.current = session;
      setCaptureState('scanning');
      try {
        const availableCameras = await scannerAdapter.listCameras();
        if (generationRef.current === generation) {
          setCameras(availableCameras);
        }
      } catch {
        if (generationRef.current === generation) {
          setStatusKey('scanner.cameraListUnavailable');
        }
      }
    } catch (error: unknown) {
      if (generationRef.current === generation) {
        releaseCamera();
        setCaptureState('idle');
        setStatusKey(cameraErrorKey(error));
      }
    }
  }

  // Without a camera, a scanner that works as a keyboard is the next way to read the card, and it types where the focus is.
  useEffect(() => {
    if (
      codeField === 'scannerInput' &&
      cameraFailureKeys.has(statusKey) &&
      codeInputRef.current !== null
    ) {
      focusQuietly(codeInputRef.current);
    }
  }, [codeField, statusKey]);

  const startCameraRef = useRef(startCamera);
  startCameraRef.current = startCamera;
  const startOnMountRef = useRef(startCameraOnMount);
  useEffect(() => {
    if (!startOnMountRef.current) {
      return undefined;
    }

    // Deferred so that a mount React undoes at once (strict mode) never opens the camera twice.
    const timer = window.setTimeout(() => void startCameraRef.current(), 0);
    return () => window.clearTimeout(timer);
  }, []);

  async function handleImageChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.currentTarget.files?.[0];
    event.currentTarget.value = '';
    if (file === undefined || decodedRef.current || decodePendingRef.current) {
      return;
    }

    if (!file.type.startsWith('image/')) {
      setStatusKey('scanner.invalidImage');
      return;
    }

    stopCamera();
    const generation = generationRef.current;
    decodePendingRef.current = true;
    setProcessingImage(true);
    setStatusKey(null);
    let value: string;
    try {
      value = await scannerAdapter.decodeImage(file);
    } catch {
      if (generationRef.current === generation) {
        decodePendingRef.current = false;
        setProcessingImage(false);
        setStatusKey('scanner.unreadable');
      }
      return;
    }

    if (generationRef.current !== generation) {
      return;
    }

    decodePendingRef.current = false;
    setProcessingImage(false);
    handleDecoded(value);
  }

  function useManualValue() {
    if (manualValue.trim().length === 0 || decodedRef.current || decodePendingRef.current) {
      return;
    }

    handleDecoded(manualValue);
  }

  return (
    <section className="qr-capture hud-inset hud-cut hud-frame" aria-labelledby="scanner-heading">
      <h2 id="scanner-heading">{t('scanner.heading')}</h2>
      <p className="scanner-description">{t(scannerDescriptions[codeField])}</p>

      <div className="scanner-camera">
        <video
          ref={videoRef}
          aria-label={t('scanner.cameraPreview')}
          autoPlay
          muted
          playsInline
          hidden={captureState !== 'scanning' && captureState !== 'starting'}
        />
        {captureState === 'idle' && (
          <HudButton
            disabled={availability !== 'available' || processingImage}
            onClick={() => void startCamera(selectedCameraId || undefined)}
          >
            {t('scanner.startCamera')}
          </HudButton>
        )}
        {(captureState === 'starting' || processingImage) && (
          <p role="status">
            {processingImage ? t('scanner.decodingImage') : t('scanner.starting')}
          </p>
        )}
        {captureState === 'scanning' && (
          <div className="scanner-controls">
            {cameras.length > 1 && (
              <HudField label={t('scanner.selectCamera')}>
                <select
                  aria-label={t('scanner.selectCamera')}
                  value={selectedCameraId}
                  onChange={(event) => {
                    setSelectedCameraId(event.currentTarget.value);
                    void startCamera(event.currentTarget.value || undefined);
                  }}
                >
                  <option value="">{t('scanner.defaultCamera')}</option>
                  {cameras.map((camera) => (
                    <option key={camera.deviceId} value={camera.deviceId}>
                      {camera.label}
                    </option>
                  ))}
                </select>
              </HudField>
            )}
            <HudButton onClick={stopCamera}>{t('scanner.stopCamera')}</HudButton>
          </div>
        )}
        {captureState === 'captured' && (
          <HudButton
            onClick={() => {
              decodedRef.current = false;
              setStatusKey(null);
              setCaptureState('idle');
            }}
          >
            {t('scanner.rescan')}
          </HudButton>
        )}
      </div>

      {availability === 'insecure-context' && (
        <p className="scanner-hint">
          {t(scannerStatusKey(codeField, 'scanner.secureContextRequired'))}
        </p>
      )}
      {availability === 'unsupported' && (
        <p className="scanner-hint">{t(scannerStatusKey(codeField, 'scanner.unsupported'))}</p>
      )}
      {statusKey !== null && (
        <p className="scanner-status" role="status">
          {t(scannerStatusKey(codeField, statusKey))}
        </p>
      )}

      <label className="field">
        <span>{t('scanner.imageLabel')}</span>
        <input
          type="file"
          accept="image/*"
          disabled={processingImage || captureState === 'captured'}
          onChange={(event) => void handleImageChange(event)}
        />
      </label>

      {codeField !== 'none' && (
        <div className="scanner-manual-entry">
          <HudField
            label={t(codeField === 'manual' ? 'scanner.manualLabel' : 'scanner.scannerInput')}
          >
            <input
              ref={codeInputRef}
              {...(codeField === 'manual' ? maskedCodeInputProps() : { type: 'text' })}
              autoComplete="off"
              spellCheck={false}
              value={manualValue}
              disabled={processingImage || captureState === 'captured'}
              onChange={(event) => setManualValue(event.currentTarget.value)}
              onKeyDown={(event) => {
                if (event.key === 'Enter') {
                  event.preventDefault();
                }
              }}
            />
          </HudField>
          <HudButton
            variant="main"
            disabled={manualValue.trim().length === 0 || captureState === 'captured'}
            onClick={useManualValue}
          >
            {t('scanner.useCode')}
          </HudButton>
        </div>
      )}
    </section>
  );
}
