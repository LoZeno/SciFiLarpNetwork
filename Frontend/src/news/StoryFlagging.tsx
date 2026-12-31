import { useEffect, useState } from 'react';
import type { SirenAction } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { FrontLayer } from '../signedIn/FrontLayer';
import { checkStory, notFoundCode } from './newsFeed';

/**
 * **Flag as fake** (SPEC-71): asks first, and then says when the check found no proof. The server never tells why, so
 * neither does this. The question closes when the story can no longer be checked: its mark, or its end, says why.
 */
export function StoryFlagging({
  action,
  title,
  isLostAccess,
  onFlagged,
}: {
  /** `null` when the character cannot check the story, or when it is flagged already. */
  readonly action: SirenAction | null;
  readonly title: string;
  readonly isLostAccess: (code: string) => boolean;
  readonly onFlagged: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [asking, setAsking] = useState(false);
  const [checking, setChecking] = useState(false);
  const [foundNothing, setFoundNothing] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const question = t('newsFeed.flagConfirmation').replace('{0}', () => title);

  useEffect(() => {
    if (action === null) {
      setAsking(false);
      setFoundNothing(false);
    }
  }, [action]);

  function ask() {
    setFoundNothing(false);
    setFailure(null);
    setAsking(true);
  }

  function cancel() {
    if (!checking) {
      setAsking(false);
    }
  }

  async function check(checkAction: SirenAction) {
    setChecking(true);
    setFailure(null);
    try {
      const isProvenFake = await checkStory(client, checkAction);
      setAsking(false);
      setFoundNothing(!isProvenFake);
      if (isProvenFake) {
        onFlagged();
      }
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isLostAccess(code)) {
        setFailure(code);
      }
    }
    setChecking(false);
  }

  return (
    <>
      {action !== null && foundNothing && (
        <StatusMessage kind="warning" word={t('newsFeed.noProof')} />
      )}
      {action !== null && (
        <div className="form-buttons">
          <HudButton onClick={ask}>{t('newsFeed.flagAsFake')}</HudButton>
        </div>
      )}
      <FrontLayer
        open={asking && action !== null}
        size="question"
        label={question}
        onDismiss={cancel}
      >
        {failure !== null && (
          <StatusMessage kind="error">
            <p>
              {t(failure === notFoundCode ? 'newsFeed.notInTheNews' : errorMessageKey(failure))}
            </p>
          </StatusMessage>
        )}
        <StatusMessage kind="warning" role="alert">
          <p>{question}</p>
          <div className="form-buttons">
            <HudButton
              variant="main"
              disabled={checking}
              onClick={() => action !== null && void check(action)}
            >
              {t('newsFeed.flagAsFake')}
            </HudButton>
            <HudButton disabled={checking} onClick={cancel}>
              {t('common.cancel')}
            </HudButton>
          </div>
        </StatusMessage>
      </FrontLayer>
    </>
  );
}
