import { useEffect, useRef, type RefObject } from 'react';
import { typedAddress } from '../contacts/contacts';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { useLocale } from '../i18n/LocaleProvider';
import { isMarked, type MessageDraft, type Recipient } from './messageDraft';

/**
 * The recipients of a draft, one per row: typed addresses, the unedited sender of a reply, and picked contacts. A
 * refused send marks the rows it named, in words as well as in colour.
 */
export function RecipientList({
  draft,
  disabled,
  canAdd,
  onEdit,
  onRemove,
  onAddAddress,
  onChooseContact,
}: {
  readonly draft: MessageDraft;
  readonly disabled: boolean;
  readonly canAdd: boolean;
  readonly onEdit: (key: number, address: string) => void;
  readonly onRemove: (key: number) => void;
  readonly onAddAddress: () => void;
  readonly onChooseContact: () => void;
}) {
  const { t } = useLocale();
  const lastKey = draft.recipients.at(-1)?.key ?? null;
  const shownKeys = useRef<number | null>(lastKey);
  const lastField = useRef<HTMLInputElement>(null);

  /** Only a row the player has just added takes the focus, never one shown when the draft opens. */
  useEffect(() => {
    if (lastKey !== null && shownKeys.current !== null && lastKey > shownKeys.current) {
      lastField.current?.focus();
    }
    shownKeys.current = lastKey;
  }, [lastKey]);

  return (
    <fieldset className="mailbox-recipients">
      <legend>{t('messages.recipients')}</legend>
      <ul>
        {draft.recipients.map((recipient, index) => (
          <li key={recipient.key} className="mailbox-recipient">
            <RecipientRow
              recipient={recipient}
              number={index + 1}
              isMarked={isMarked(draft, recipient)}
              disabled={disabled}
              fieldRef={recipient.key === lastKey ? lastField : undefined}
              onEdit={(address) => onEdit(recipient.key, address)}
            />
            <HudButton
              aria-label={`${t('messages.removeRecipient')}: ${recipientName(recipient, index + 1, t)}`}
              disabled={disabled}
              onClick={() => onRemove(recipient.key)}
            >
              {t('messages.removeRecipient')}
            </HudButton>
          </li>
        ))}
      </ul>
      <div className="form-buttons">
        <HudButton disabled={disabled || !canAdd} onClick={onAddAddress}>
          {t('messages.addRecipient')}
        </HudButton>
        <HudButton disabled={disabled || !canAdd} onClick={onChooseContact}>
          {t('mailbox.chooseContact')}
        </HudButton>
      </div>
    </fieldset>
  );
}

function RecipientRow({
  recipient,
  number,
  isMarked,
  disabled,
  fieldRef,
  onEdit,
}: {
  readonly recipient: Recipient;
  readonly number: number;
  readonly isMarked: boolean;
  readonly disabled: boolean;
  readonly fieldRef: RefObject<HTMLInputElement | null> | undefined;
  readonly onEdit: (address: string) => void;
}) {
  const { t } = useLocale();
  const markId = `recipient-mark-${recipient.key}`;
  if (recipient.kind === 'contact') {
    return (
      <div className="mailbox-recipient-contact">
        <span className="mailbox-recipient-name">{recipient.name}</span>{' '}
        <span>{recipient.address}</span>
        {isMarked && (
          <p id={markId} className="mailbox-mark">
            {t('mailbox.contactChanged')}
          </p>
        )}
      </div>
    );
  }
  return (
    <div className="mailbox-recipient-field">
      <HudField label={addressLabel(number, t)}>
        <input
          ref={fieldRef}
          type="text"
          autoComplete="off"
          autoCapitalize="none"
          spellCheck={false}
          placeholder={t('contacts.addressPlaceholder')}
          value={recipient.address}
          disabled={disabled}
          aria-invalid={isMarked || undefined}
          aria-describedby={isMarked ? markId : undefined}
          onChange={(event) => onEdit(typedAddress(event.currentTarget.value))}
        />
      </HudField>
      {isMarked && (
        <p id={markId} className="mailbox-mark">
          {t('mailbox.checkAddress')}
        </p>
      )}
    </div>
  );
}

function addressLabel(number: number, t: (key: string) => string): string {
  return t('mailbox.recipientAddress').replace('{0}', String(number));
}

function recipientName(recipient: Recipient, number: number, t: (key: string) => string) {
  if (recipient.kind === 'contact') {
    return recipient.name;
  }
  return recipient.address === '' ? addressLabel(number, t) : recipient.address;
}
