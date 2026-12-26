const lastAnimations = new WeakMap<Element, Animation>();

/**
 * Animates `element`, and keeps the animation for as long as the element exists. Every animation in the client goes
 * through here, because of a fault in Chrome (SPEC-62). When Chrome throws away an element's finished animations while
 * a panel in front makes the page inert, it wrongly keeps a copy of the inert style. The element's next animation
 * brings that copy back, and the element ignores all input. An animation that is still referenced is not thrown away.
 */
export function animate(
  element: Element,
  frames: Keyframe[],
  timing: KeyframeAnimationOptions,
): Animation {
  const animation = element.animate(frames, timing);
  lastAnimations.set(element, animation);
  return animation;
}
