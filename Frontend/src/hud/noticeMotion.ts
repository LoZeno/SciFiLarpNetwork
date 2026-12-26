import { animate } from './animate';
import { canAnimate, whenFinished } from './crtMotion';

const timing: KeyframeAnimationOptions = { duration: 250, easing: 'ease-out', fill: 'both' };
const shut = { transform: 'scaleX(0.4)', clipPath: 'inset(0 50%)' };
const open = { transform: 'scaleX(1)', clipPath: 'inset(-8px)' };

/** @returns a function that stops the animation and shows the element as it is. */
export function expandFromCentre(element: HTMLElement): () => void {
  if (!canAnimate(element)) {
    return () => undefined;
  }
  const cancel = whenFinished([animate(element, [shut, open], timing)], () => cancel());
  return cancel;
}

/**
 * @param onShut Called when nothing is left to see: at once when the element cannot be animated.
 * @returns a function that stops the animation, after which `onShut` is not called.
 */
export function shrinkToCentre(element: HTMLElement, onShut: () => void): () => void {
  if (!canAnimate(element)) {
    onShut();
    return () => undefined;
  }
  return whenFinished([animate(element, [open, shut], timing)], onShut);
}
