import type { CSSProperties, ReactNode } from 'react';
import { networkBackgroundUrl, networkTheme } from './networkThemes';

export interface NetworkBackgroundProps {
  readonly theme: string;
  readonly imageUrl?: string;
  readonly children?: ReactNode;
}

/**
 * Fills its area with the network's uploaded image, or its theme's background when there is none,
 * anchored to the bottom right without stretching. Exposes the theme colours as `--theme-base` and
 * `--theme-light` to its children.
 */
export function NetworkBackground({ theme, imageUrl, children }: NetworkBackgroundProps) {
  const look = networkTheme(theme);
  const style = {
    backgroundImage: `url("${networkBackgroundUrl(theme, imageUrl)}")`,
    '--theme-base': look.base,
    '--theme-light': look.light,
  } as CSSProperties;

  return (
    <div className="network-background" data-testid="network-background" style={style}>
      {children}
    </div>
  );
}
