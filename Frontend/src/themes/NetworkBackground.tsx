import type { ReactNode } from 'react';
import { networkBackgroundUrl, networkTheme } from './networkThemes';

export interface NetworkBackgroundProps {
  readonly theme: string;
  readonly imageUrl?: string;
  readonly children?: ReactNode;
}

/**
 * Fills its area with the network's uploaded image, or its theme's background when there is none, anchored to the
 * bottom right without stretching. Its `data-theme` is the resolved theme name, so the generated palette blocks
 * (SPEC-53) colour everything inside it; an unknown name resolves to Blue.
 */
export function NetworkBackground({ theme, imageUrl, children }: NetworkBackgroundProps) {
  return (
    <div
      className="network-background"
      data-testid="network-background"
      data-theme={networkTheme(theme).name}
      style={{ backgroundImage: `url("${networkBackgroundUrl(theme, imageUrl)}")` }}
    >
      {children}
    </div>
  );
}
