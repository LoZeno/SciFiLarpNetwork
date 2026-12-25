import type { QrScanner } from '../../src/scanning/qrScanner';

/** The camera is on and has not read a card yet. */
export const nothingYet = 'nothing yet';

/** What the camera reads as soon as it starts; `null` while the player refuses the camera. */
export const camera: { reads: string | null } = { reads: null };

/**
 * Takes the place of the scanner module in a test:
 * `vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'))`.
 */
export function createBrowserQrScanner(): QrScanner {
  return {
    getCameraAvailability: () => 'available',
    listCameras: async () => [],
    startCamera: async (_video, _deviceId, onDecoded) => {
      const { reads } = camera;
      if (reads === null) {
        throw new DOMException('Denied', 'NotAllowedError');
      }
      if (reads !== nothingYet) {
        queueMicrotask(() => onDecoded(reads));
      }
      return { stop: () => undefined };
    },
    decodeImage: async () => {
      throw new Error('No image is read in these tests');
    },
  };
}
