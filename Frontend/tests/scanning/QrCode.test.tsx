import { cleanup, render } from '@testing-library/react';
import {
  BinaryBitmap,
  GlobalHistogramBinarizer,
  QRCodeReader,
  RGBLuminanceSource,
} from '@zxing/library';
import { afterEach, describe, expect, it } from 'vitest';
import { QrCode } from '../../src/scanning/QrCode';

const pixelsPerModule = 4;

/** The drawing as the greyscale picture a camera would take of it. */
function pictureOf(svg: SVGSVGElement): RGBLuminanceSource {
  const size = Number(svg.getAttribute('viewBox')!.split(' ')[2]) * pixelsPerModule;
  const pixels = new Uint8ClampedArray(size * size).fill(255);
  for (const [, x, y] of svg
    .querySelector('path')!
    .getAttribute('d')!
    .matchAll(/M(\d+) (\d+)h1v1h-1z/g)) {
    for (let row = 0; row < pixelsPerModule; row++) {
      const start = (Number(y) * pixelsPerModule + row) * size + Number(x) * pixelsPerModule;
      pixels.fill(0, start, start + pixelsPerModule);
    }
  }
  return new RGBLuminanceSource(pixels, size, size);
}

describe('QR code of a request code (WEBFORM-22)', () => {
  afterEach(cleanup);

  it('scans as the text it was drawn from', () => {
    const { container } = render(<QrCode text="K7M2QX" label="Request code" />);
    const picture = pictureOf(container.querySelector('svg')!);
    const scanned = new QRCodeReader().decode(
      new BinaryBitmap(new GlobalHistogramBinarizer(picture)),
    );

    expect(scanned.getText()).toBe('K7M2QX');
  });
});
