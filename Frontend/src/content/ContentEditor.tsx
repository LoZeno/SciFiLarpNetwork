import { buttons, press, type Button, type TextSelection } from 'markdown-toolbar-actions';
import { useId, useLayoutEffect, useRef, useState } from 'react';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { ContentDisplay } from './ContentDisplay';
import { useContentPreview, type RequestPreview } from './useContentPreview';

const noMedia = () => null;

const panes = ['write', 'preview'] as const;
type Pane = (typeof panes)[number];

/**
 * Writes a content Markdown text, with a toolbar and the server's preview of it (WEBFORM-34). The preview stands beside
 * the text on wide screens; on phones the **Write** and **Preview** tabs show one of them.
 */
export function ContentEditor({
  label,
  text,
  disabled,
  onChange,
  requestPreview,
  mediaAddress = noMedia,
}: {
  readonly label: string;
  readonly text: string;
  readonly disabled: boolean;
  readonly onChange: (text: string) => void;
  readonly requestPreview: RequestPreview;
  /** Where the preview loads a picture or video; without it, media shows as unavailable. */
  readonly mediaAddress?: (mediaId: string) => string | null;
}) {
  const { t } = useLocale();
  const id = useId();
  const [chosen, setChosen] = useState<Pane>('write');
  const textArea = useRef<HTMLTextAreaElement>(null);
  const toSelect = useRef<TextSelection | null>(null);

  useLayoutEffect(() => {
    if (toSelect.current !== null) {
      textArea.current?.focus();
      textArea.current?.setSelectionRange(toSelect.current.start, toSelect.current.end);
      toSelect.current = null;
    }
  }, [text]);

  function use(button: Button) {
    // A text area counts every line break as one character, also where the stored text has the two of Windows.
    const shown = textArea.current?.value ?? text;
    const { selectionStart = shown.length, selectionEnd = shown.length } = textArea.current ?? {};
    const edited = press(button, { text: shown, start: selectionStart, end: selectionEnd });
    if (edited.text === shown) {
      textArea.current?.focus();
      textArea.current?.setSelectionRange(edited.start, edited.end);
      return;
    }
    toSelect.current = edited;
    onChange(edited.text);
  }

  function paneProps(pane: Pane) {
    return {
      id: `${id}-${pane}`,
      role: 'tabpanel',
      'aria-labelledby': `${id}-${pane}-tab`,
      className: pane === chosen ? 'content-pane' : 'content-pane content-pane-behind',
    };
  }

  return (
    <div className="content-editor">
      <div className="content-tabs" role="tablist" aria-label={label}>
        {panes.map((pane) => (
          <HudButton
            key={pane}
            id={`${id}-${pane}-tab`}
            role="tab"
            aria-selected={pane === chosen}
            aria-controls={`${id}-${pane}`}
            className={pane === chosen ? 'content-tab-chosen' : undefined}
            onClick={() => setChosen(pane)}
          >
            {t(`contentEditor.${pane}`)}
          </HudButton>
        ))}
      </div>
      <div {...paneProps('write')}>
        <div className="content-toolbar" role="toolbar" aria-label={t('contentEditor.toolbar')}>
          {buttons.map((button) => (
            <HudButton key={button} disabled={disabled} onClick={() => use(button)}>
              {t(`contentEditor.${button}`)}
            </HudButton>
          ))}
        </div>
        <HudField label={label}>
          <textarea
            ref={textArea}
            rows={10}
            value={text}
            disabled={disabled}
            onChange={(event) => onChange(event.currentTarget.value)}
          />
        </HudField>
      </div>
      <div {...paneProps('preview')}>
        <p className="content-preview-title">{t('contentEditor.preview')}</p>
        <Preview text={text} requestPreview={requestPreview} mediaAddress={mediaAddress} />
      </div>
    </div>
  );
}

function Preview({
  text,
  requestPreview,
  mediaAddress,
}: {
  readonly text: string;
  readonly requestPreview: RequestPreview;
  readonly mediaAddress: (mediaId: string) => string | null;
}) {
  const { t } = useLocale();
  const preview = useContentPreview(text, requestPreview);
  return (
    <div className="content-preview hud-cut hud-frame hud-inset" aria-live="off">
      {preview.state === 'shown' ? (
        <ContentDisplay blocks={preview.blocks} mediaAddress={mediaAddress} />
      ) : (
        <p className="content-media" role="status">
          {t(errorMessageKey(preview.code))}
        </p>
      )}
    </div>
  );
}
