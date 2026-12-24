import { useSessionState } from '../signedIn/sessionMemory';
import { useWarnBeforeUnload } from '../signedIn/unsavedText';
import { hasContent, mailboxDraftKey, type MessageDraft } from './messageDraft';

/**
 * Warns before a reload or a closed tab while an unsent message holds text. It is mounted for the whole session, as
 * the draft is, so it warns with the panel closed or on another page too (SPEC-58).
 */
export function DraftUnloadWarning() {
  const [draft] = useSessionState<MessageDraft | null>(mailboxDraftKey, () => null);
  useWarnBeforeUnload(draft !== null && hasContent(draft));
  return null;
}
