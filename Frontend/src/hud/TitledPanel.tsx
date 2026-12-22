import type { ReactNode } from 'react';

/** A HUD panel with a title tab above its top-left corner (SPEC-53); the tab holds the panel's heading. */
export function TitledPanel({
  title,
  headingLevel = 2,
  className,
  children,
}: {
  readonly title: string;
  readonly headingLevel?: 1 | 2;
  readonly className?: string;
  readonly children: ReactNode;
}) {
  const Heading = headingLevel === 1 ? 'h1' : 'h2';
  return (
    <section className={className === undefined ? 'hud-tab-panel' : `hud-tab-panel ${className}`}>
      <div className="hud-tab-row">
        <Heading className="hud-tab hud-cut hud-frame">
          <span key={title} className="hud-typed">
            {title}
          </span>
        </Heading>
        <span className="hud-stripes" aria-hidden="true" />
      </div>
      <div className="hud-panel-frame hud-cut hud-frame">
        <div className="hud-panel">{children}</div>
      </div>
    </section>
  );
}
