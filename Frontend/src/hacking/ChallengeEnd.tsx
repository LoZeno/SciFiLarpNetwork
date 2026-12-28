import { useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { focusHeading } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { StatusMessage, type StatusKind } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { BehindContext } from '../signedIn/layers';
import { ChallengeCooldown } from './ChallengeCooldown';

/**
 * How a challenge ended. It takes the focus, since what had it is gone: at once, or when the question in front of it has
 * closed.
 */
export function ChallengeEnd({
  kind,
  word,
  children,
}: {
  readonly kind: StatusKind;
  readonly word?: string;
  readonly children?: ReactNode;
}) {
  const box = useRef<HTMLDivElement>(null);
  const isBehind = useContext(BehindContext);
  useEffect(() => {
    if (box.current !== null && !isBehind) {
      focusHeading(box.current);
    }
  }, [isBehind]);
  return (
    <div ref={box}>
      <StatusMessage kind={kind} {...(word === undefined ? {} : { word })}>
        {children}
      </StatusMessage>
    </div>
  );
}

/** A lost challenge, with the wait until the next try and then a way to it. */
export function ChallengeFailed({
  word,
  cooldownSeconds,
  onTryAgain,
}: {
  readonly word: string;
  readonly cooldownSeconds: number | null;
  readonly onTryAgain: () => void;
}) {
  const { t } = useLocale();
  const [isWaiting, setIsWaiting] = useState(cooldownSeconds !== null);
  return (
    <ChallengeEnd kind="error" word={word}>
      {isWaiting && cooldownSeconds !== null ? (
        <ChallengeCooldown seconds={cooldownSeconds} onOver={() => setIsWaiting(false)} />
      ) : (
        <HudButton variant="main" onClick={onTryAgain}>
          {t('hacking.tryAgain')}
        </HudButton>
      )}
    </ChallengeEnd>
  );
}
