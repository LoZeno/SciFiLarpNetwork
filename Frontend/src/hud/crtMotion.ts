/** Animations that switch a box of panels on from a line and off into one, like an old CRT television (SPEC-58). */

import { animate } from './animate';

const switchOffMs = 270;
const switchOnMs = 300;
/** Panels in front switch faster than whole pages. */
const quickPace = 0.65;

const open = { transform: 'scaleY(1)', clipPath: 'inset(-24px)', filter: 'brightness(1)' };
const flat = { transform: 'scaleY(0.006)', clipPath: 'inset(-24px)', filter: 'brightness(2.5)' };
const gone = { ...flat, clipPath: 'inset(-24px 50%)' };

export interface CrtParts {
  readonly tube: HTMLElement;
  readonly line: HTMLElement;
}

/** Whether `element` can be animated: not with reduced motion on, nor in a browser without Web Animations. */
export function canAnimate(element: Element): boolean {
  return (
    typeof element.animate === 'function' &&
    !window.matchMedia('(prefers-reduced-motion: reduce)').matches
  );
}

/** Puts the line in the middle of what the player sees of the tube, because a long page reaches below the screen. */
function placeLine({ tube, line }: CrtParts): void {
  const box = tube.getBoundingClientRect();
  const view = tube.closest('.page-region, .front-layer')?.getBoundingClientRect();
  const top = Math.max(box.top, view?.top ?? 0);
  const bottom = Math.min(box.bottom, view?.bottom ?? window.innerHeight);
  const middle = `${(top + bottom) / 2 - box.top}px`;
  tube.style.transformOrigin = `50% ${middle}`;
  line.style.top = middle;
}

function play(
  parts: CrtParts,
  duration: number,
  tubeFrames: Keyframe[],
  lineFrames: Keyframe[],
): readonly Animation[] {
  placeLine(parts);
  const timing: KeyframeAnimationOptions = { duration, easing: 'ease-in-out', fill: 'both' };
  return [animate(parts.tube, tubeFrames, timing), animate(parts.line, lineFrames, timing)];
}

/** @returns a function that cancels the animations, after which `then` is not called. */
export function whenFinished(animations: readonly Animation[], then: () => void): () => void {
  let active = true;
  const cancel = () => {
    active = false;
    animations.forEach((animation) => animation.cancel());
  };
  void Promise.all(animations.map((animation) => animation.finished)).then(
    () => {
      if (active) {
        then();
      }
    },
    () => undefined,
  );
  return cancel;
}

/** @returns a function that stops the animation and shows the tube as it is. */
export function switchOn(parts: CrtParts, quick: boolean): () => void {
  if (!canAnimate(parts.tube)) {
    return () => undefined;
  }

  const animations = play(
    parts,
    switchOnMs * (quick ? quickPace : 1),
    [gone, { ...flat, offset: 0.33 }, open],
    [
      { opacity: 1, transform: 'scaleX(0)' },
      { opacity: 1, transform: 'scaleX(1)', offset: 0.33 },
      { opacity: 0, transform: 'scaleX(1)' },
    ],
  );
  const cancel = whenFinished(animations, () => cancel());
  return cancel;
}

/**
 * @param onOff Called when nothing is left to see: at once when the tube cannot be animated.
 * @returns a function that stops the animation, after which `onOff` is not called.
 */
export function switchOff(parts: CrtParts, quick: boolean, onOff: () => void): () => void {
  if (!canAnimate(parts.tube)) {
    onOff();
    return () => undefined;
  }

  const animations = play(
    parts,
    switchOffMs * (quick ? quickPace : 1),
    [open, { ...flat, offset: 0.63 }, gone],
    [
      { opacity: 0, transform: 'scaleX(1)' },
      { opacity: 0, transform: 'scaleX(1)', offset: 0.4 },
      { opacity: 1, transform: 'scaleX(1)', offset: 0.63 },
      { opacity: 1, transform: 'scaleX(0)' },
    ],
  );
  return whenFinished(animations, onOff);
}
