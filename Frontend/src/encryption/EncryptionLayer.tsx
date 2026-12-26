import { useRef, type ReactNode, type RefObject } from 'react';
import { FrontLayer } from '../signedIn/FrontLayer';

/**
 * The pop-over of an encryption request. Dismissing it does what its content put in the ref that `children` receive,
 * since only the content knows the request to give up.
 */
export function EncryptionLayer({
  open,
  label,
  children,
}: {
  readonly open: boolean;
  readonly label: string;
  readonly children: (dismiss: RefObject<() => void>) => ReactNode;
}) {
  const dismiss = useRef<() => void>(() => undefined);
  return (
    <FrontLayer open={open} label={label} onDismiss={() => dismiss.current()}>
      {children(dismiss)}
    </FrontLayer>
  );
}
