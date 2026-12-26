import { QRCodeDecoderErrorCorrectionLevel, QRCodeEncoder } from '@zxing/library';
import { useMemo } from 'react';

/** The empty border a scanner needs around a QR code, in modules. */
const quietZone = 4;

/** Draws `text` as a QR code, always dark on white so that it scans in every theme. */
export function QrCode({ text, label }: { readonly text: string; readonly label: string }) {
  const { size, path } = useMemo(() => drawing(text), [text]);
  return (
    <svg
      className="qr-code"
      viewBox={`0 0 ${size} ${size}`}
      role="img"
      aria-label={label}
      shapeRendering="crispEdges"
    >
      <rect width={size} height={size} fill="#fff" />
      <path d={path} fill="#000" />
    </svg>
  );
}

function drawing(text: string): { readonly size: number; readonly path: string } {
  const modules = QRCodeEncoder.encode(text, QRCodeDecoderErrorCorrectionLevel.M).getMatrix();
  const path: string[] = [];
  for (let y = 0; y < modules.getHeight(); y++) {
    for (let x = 0; x < modules.getWidth(); x++) {
      if (modules.get(x, y) === 1) {
        path.push(`M${x + quietZone} ${y + quietZone}h1v1h-1z`);
      }
    }
  }
  return { size: modules.getWidth() + 2 * quietZone, path: path.join('') };
}
