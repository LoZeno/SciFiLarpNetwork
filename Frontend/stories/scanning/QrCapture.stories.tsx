import type { Decorator, Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, fn, userEvent, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { QrCapture } from '../../src/scanning/QrCapture';
import type { CameraAvailability, QrCamera, QrScanner } from '../../src/scanning/qrScanner';
import { inChosenTheme } from '../support/inChosenTheme';
import { storyText } from '../support/playerStory';
import './qrCaptureStory.css';

const atScannerWidth: Decorator = (Story) => (
  <div className="qr-capture-story">
    <Story />
  </div>
);

interface FakeScannerOptions {
  readonly availability?: CameraAvailability;
  readonly cameras?: readonly QrCamera[];
  /** The camera list fails to load after the camera starts. */
  readonly cameraListFails?: boolean;
  /** The camera never finishes starting. */
  readonly cameraStartPending?: boolean;
  /** The camera fails to start with this error. */
  readonly cameraError?: Error;
  /** The camera reads this code as soon as it starts; without one it keeps scanning. */
  readonly cameraCode?: string;
  /** A chosen image is never finished decoding. */
  readonly imageDecodePending?: boolean;
  /** The code read from a chosen image; without one the image is unreadable. */
  readonly imageCode?: string;
}

const never = <T,>() => new Promise<T>(() => undefined);

/** A scanner with no real camera or decoder, so every state shows the same in every browser and in tests. */
function fakeScanner({
  availability = 'available',
  cameras = [],
  cameraListFails = false,
  cameraStartPending = false,
  cameraError,
  cameraCode,
  imageDecodePending = false,
  imageCode,
}: FakeScannerOptions = {}): QrScanner {
  return {
    getCameraAvailability: () => availability,
    listCameras: () =>
      cameraListFails
        ? Promise.reject(new Error('Camera list unavailable'))
        : Promise.resolve(cameras),
    startCamera: (_video, _deviceId, onDecoded) => {
      if (cameraStartPending) {
        return never();
      }

      if (cameraError !== undefined) {
        return Promise.reject(cameraError);
      }

      if (cameraCode !== undefined) {
        window.setTimeout(() => onDecoded(cameraCode), 0);
      }

      return Promise.resolve({ stop: () => undefined });
    },
    decodeImage: () => {
      if (imageDecodePending) {
        return never();
      }

      return imageCode === undefined
        ? Promise.reject(new Error('No QR code in the image'))
        : Promise.resolve(imageCode);
    },
  };
}

const meta = {
  title: 'Scanning/QR capture',
  component: QrCapture,
  decorators: [atScannerWidth, inChosenTheme],
  args: { onScan: fn(), scanner: fakeScanner() },
} satisfies Meta<typeof QrCapture>;

export default meta;
type Story = StoryObj<typeof meta>;

async function expectText(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key)),
  ).toBeVisible();
}

async function startCamera(context: StoryContext) {
  await userEvent.click(
    await within(context.canvasElement).findByRole('button', {
      name: storyText(context, 'scanner.startCamera'),
    }),
  );
}

async function chooseFile(context: StoryContext, file: File) {
  // Some file pickers let any file through, so the picker's image filter is skipped to reach the component's own check.
  await userEvent
    .setup({ applyAccept: false })
    .upload(
      await within(context.canvasElement).findByLabelText(storyText(context, 'scanner.imageLabel')),
      file,
    );
}

function chooseImage(context: StoryContext) {
  return chooseFile(context, new File(['image'], 'card.png', { type: 'image/png' }));
}

export const Ready: Story = {
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByRole('button', {
        name: storyText(context, 'scanner.startCamera'),
      }),
    ).toBeEnabled();
  },
};

export const WithoutManualEntry: Story = {
  args: { codeField: 'none' },
  play: (context) => expectText(context, 'scanner.descriptionWithoutManualEntry'),
};

/** For cards that print only a QR code: the field is there for a scanner that works as a keyboard. */
export const WithScannerInput: Story = {
  args: { codeField: 'scannerInput' },
  play: async (context) => {
    const canvas = within(context.canvasElement);
    await userEvent.type(
      await canvas.findByLabelText(storyText(context, 'scanner.scannerInput')),
      'QX7-41P',
    );
    await userEvent.click(
      canvas.getByRole('button', { name: storyText(context, 'scanner.useCode') }),
    );
    await expect(context.args.onScan).toHaveBeenCalledWith('QX7-41P');
  },
};

export const WithScannerInputAndNoCamera: Story = {
  args: {
    codeField: 'scannerInput',
    scanner: fakeScanner({ cameraError: new DOMException('None', 'NotFoundError') }),
  },
  play: async (context) => {
    await startCamera(context);
    await expectText(context, 'scanner.noCameraWithScannerInput');
  },
};

export const Scanning: Story = {
  play: async (context) => {
    await startCamera(context);
    await expectText(context, 'scanner.stopCamera');
  },
};

export const ScanningWithSeveralCameras: Story = {
  args: {
    scanner: fakeScanner({
      cameras: [
        { deviceId: 'front', label: 'Front camera' },
        { deviceId: 'back', label: 'Back camera' },
      ],
    }),
  },
  play: async (context) => {
    await startCamera(context);
    await expect(
      await within(context.canvasElement).findByRole('combobox', {
        name: storyText(context, 'scanner.selectCamera'),
      }),
    ).toBeVisible();
  },
};

export const CapturedFromCamera: Story = {
  args: { scanner: fakeScanner({ cameraCode: 'QX7-41P' }) },
  play: async (context) => {
    await startCamera(context);
    await expectText(context, 'scanner.captured');
    await expect(context.args.onScan).toHaveBeenCalledWith('QX7-41P');
  },
};

export const CapturedFromImage: Story = {
  args: { scanner: fakeScanner({ imageCode: 'QX7-41P' }) },
  play: async (context) => {
    await chooseImage(context);
    await expectText(context, 'scanner.captured');
    await expect(context.args.onScan).toHaveBeenCalledWith('QX7-41P');
  },
};

export const CapturedFromTypedCode: Story = {
  play: async (context) => {
    const canvas = within(context.canvasElement);
    await userEvent.type(
      await canvas.findByLabelText(storyText(context, 'scanner.manualLabel')),
      'QX7-41P',
    );
    await userEvent.click(
      canvas.getByRole('button', { name: storyText(context, 'scanner.useCode') }),
    );
    await expectText(context, 'scanner.captured');
    await expect(context.args.onScan).toHaveBeenCalledWith('QX7-41P');
  },
};

export const UnreadableImage: Story = {
  play: async (context) => {
    await chooseImage(context);
    await expectText(context, 'scanner.unreadable');
  },
};

export const StartingCamera: Story = {
  args: { scanner: fakeScanner({ cameraStartPending: true }) },
  play: async (context) => {
    await startCamera(context);
    await expectText(context, 'scanner.starting');
  },
};

export const StartsCameraOnMount: Story = {
  args: { startCameraOnMount: true },
  play: (context) => expectText(context, 'scanner.stopCamera'),
};

export const CameraListUnavailable: Story = {
  args: { scanner: fakeScanner({ cameraListFails: true }) },
  play: async (context) => {
    await startCamera(context);
    await expectText(context, 'scanner.cameraListUnavailable');
  },
};

export const DecodingImage: Story = {
  args: { scanner: fakeScanner({ imageDecodePending: true }) },
  play: async (context) => {
    await chooseImage(context);
    await expectText(context, 'scanner.decodingImage');
  },
};

export const NotAnImage: Story = {
  play: async (context) => {
    await chooseFile(context, new File(['text'], 'notes.txt', { type: 'text/plain' }));
    await expectText(context, 'scanner.invalidImage');
  },
};

export const PermissionDenied: Story = {
  args: { scanner: fakeScanner({ cameraError: new DOMException('Denied', 'NotAllowedError') }) },
  play: async (context) => {
    await startCamera(context);
    await expectText(context, 'scanner.permissionDenied');
  },
};

export const NoCamera: Story = {
  args: { scanner: fakeScanner({ cameraError: new DOMException('None', 'NotFoundError') }) },
  play: async (context) => {
    await startCamera(context);
    await expectText(context, 'scanner.noCamera');
  },
};

export const CameraUnavailable: Story = {
  args: { scanner: fakeScanner({ cameraError: new Error('Camera in use') }) },
  play: async (context) => {
    await startCamera(context);
    await expectText(context, 'scanner.cameraUnavailable');
  },
};

export const NeedsHttps: Story = {
  args: { scanner: fakeScanner({ availability: 'insecure-context' }) },
  play: (context) => expectText(context, 'scanner.secureContextRequired'),
};

export const UnsupportedBrowser: Story = {
  args: { scanner: fakeScanner({ availability: 'unsupported' }) },
  play: (context) => expectText(context, 'scanner.unsupported'),
};
