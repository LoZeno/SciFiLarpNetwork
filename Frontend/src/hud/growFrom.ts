import { animate } from './animate';
import { canAnimate } from './crtMotion';

export const growTiming: KeyframeAnimationOptions = { duration: 250, easing: 'ease-out' };

/** Lets `element` grow or shrink from `height` to the height it now has, moving what is below it along (SPEC-58). */
export function growFrom(element: HTMLElement, height: number): void {
  if (!canAnimate(element)) {
    return;
  }

  animate(
    element,
    [
      { height: `${height}px`, overflow: 'hidden' },
      { height: `${element.offsetHeight}px`, overflow: 'hidden' },
    ],
    growTiming,
  );
}
