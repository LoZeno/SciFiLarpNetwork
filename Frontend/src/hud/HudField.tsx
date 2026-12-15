import type { ReactNode } from 'react';

/** A labelled HUD text field or select: the cut-corner frame carries the edge and the focus ring (SPEC-53). */
export function HudField({
  label,
  className,
  children,
}: {
  readonly label: string;
  readonly className?: string;
  readonly children: ReactNode;
}) {
  return (
    <label className={className === undefined ? 'field' : `field ${className}`}>
      <span>{label}</span>
      <HudFieldFrame>{children}</HudFieldFrame>
    </label>
  );
}

export function HudFieldFrame({ children }: { readonly children: ReactNode }) {
  return <span className="hud-field hud-cut hud-frame">{children}</span>;
}
