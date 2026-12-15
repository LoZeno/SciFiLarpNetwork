import type { ButtonHTMLAttributes } from 'react';

export type HudButtonVariant = 'main' | 'dark';

/**
 * A cut-corner HUD button inside the unclipped wrapper that carries its glow (SPEC-53). `main` is the base-filled
 * main action; `dark` is every other button.
 */
export function HudButton({
  variant = 'dark',
  className,
  type = 'button',
  ...buttonProps
}: ButtonHTMLAttributes<HTMLButtonElement> & { readonly variant?: HudButtonVariant }) {
  const classes = ['button', variant === 'main' ? 'button-primary' : 'button-secondary', className]
    .filter((name) => name !== undefined)
    .join(' ');
  return (
    <span className="hud-glow">
      <button {...buttonProps} type={type} className={classes} />
    </span>
  );
}
