import type { Decorator, Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, fn, userEvent, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { QrCapture } from '../../src/scanning/QrCapture';
import type { CameraAvailability, QrCamera, QrScanner } from '../../src/scanning/qrScanner';
import { networkTheme } from '../../src/themes/networkThemes';
import { storyText, storyThemeName } from '../support/playerStory';
import '../hud/frameGallery.css';
import './qrCaptureStory.css';

/** The scanner has no network, so it is shown in the toolbar's theme, resolved as the application resolves one. */
const inChosenTheme: Decorator = (Story, context) => (
  <div className="frame-gallery" data-theme={networkTheme(storyThemeName(context.globals)).name}>
    <div className="qr-capture-story">
      <Story />
    </div>
  </div>
);

interface FakeScannerOptions {
  readonly availability?: CameraAvailability;
  readonly cameras?: readonly QrCamera[];
  /** The camera fails to start with this error. */
  readonly cameraError?: Error;
  /** The camera reads this code as soon as it starts; without one it keeps scanning. */
  readonly cameraCode?: string;
  /** The code read from a chosen image; without one the image is unreadable. */
  readonly imageCode?: string;
}

/** A scanner with no real camera or decoder, so every state shows the same in every browser and in tests. */
function fakeScanner({
  availability = 'available',
  cameras = [],
  cameraError,
  cameraCode,
  imageCode,
}: FakeScannerOptions = {}): QrScanner {
  return {
    getCameraAvailability: () => availability,
    listCameras: () => Promise.resolve(cameras),
    startCamera: (_video, _deviceId, onDecoded) => {
      if (cameraError !== undefined) {
        return Promise.reject(cameraError);
      }

      if (cameraCode !== undefined) {
        window.setTimeout(() => onDecoded(cameraCode), 0);
      }

      return Promise.resolve({ stop: () => undefined });
    },
    decodeImage: () =>
      imageCode === undefined
        ? Promise.reject(new Error('No QR code in the image'))
        : Promise.resolve(imageCode),
  };
}

const meta = {
  title: 'Scanning/QR capture',
  component: QrCapture,
  decorators: [inChosenTheme],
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

async function chooseImage(context: StoryContext) {
  await userEvent.upload(
    await within(context.canvasElement).findByLabelText(storyText(context, 'scanner.imageLabel')),
    new File(['image'], 'card.png', { type: 'image/png' }),
  );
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
  args: { showManualEntry: false },
  play: (context) => expectText(context, 'scanner.descriptionWithoutManualEntry'),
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
