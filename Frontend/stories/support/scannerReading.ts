import type { QrScanner } from '../../src/scanning/qrScanner';

/** A camera that reads `code` soon after it starts, or keeps looking when there is none to read. */
export function scannerReading(code: string | null): QrScanner {
  return {
    getCameraAvailability: () => 'available',
    listCameras: () => Promise.resolve([]),
    startCamera: (_video, _deviceId, onDecoded) => {
      if (code !== null) {
        window.setTimeout(() => onDecoded(code), 10);
      }
      return Promise.resolve({ stop: () => undefined });
    },
    decodeImage: () => Promise.reject(new Error('No QR code in the image')),
  };
}
