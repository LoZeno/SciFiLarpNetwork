import { useId, useLayoutEffect, useRef, useState } from 'react';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { ContentDisplay } from './ContentDisplay';
import { prefixLines, wrap, type TextSelection } from './contentEdits';
import { useContentPreview, type RequestPreview } from './useContentPreview';

interface Tool {
  readonly name: MessageKey;
  readonly apply: (selection: TextSelection) => TextSelection;
}

const tools: readonly Tool[] = [
  { name: 'contentEditor.bold', apply: (selection) => wrap(selection, '**') },
  { name: 'contentEditor.italic', apply: (selection) => wrap(selection, '*') },
  { name: 'contentEditor.heading', apply: (selection) => prefixLines(selection, () => '## ') },
  { name: 'contentEditor.bulletedList', apply: (selection) => prefixLines(selection, () => '- ') },
  {
    name: 'contentEditor.numberedList',
    apply: (selection) => prefixLines(selection, (position) => `${position}. `),
  },
];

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
}: {
  readonly label: string;
  readonly text: string;
  readonly disabled: boolean;
  readonly onChange: (text: string) => void;
  readonly requestPreview: RequestPreview;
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

  function use(tool: Tool) {
    const { selectionStart = text.length, selectionEnd = text.length } = textArea.current ?? {};
    const edited = tool.apply({ text, start: selectionStart, end: selectionEnd });
    if (edited.text === text) {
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
          {tools.map((tool) => (
            <HudButton key={tool.name} disabled={disabled} onClick={() => use(tool)}>
              {t(tool.name)}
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
        <Preview text={text} requestPreview={requestPreview} />
      </div>
    </div>
  );
}

function Preview({
  text,
  requestPreview,
}: {
  readonly text: string;
  readonly requestPreview: RequestPreview;
}) {
  const { t } = useLocale();
  const preview = useContentPreview(text, requestPreview);
  return (
    <div className="content-preview hud-cut hud-frame hud-inset" aria-live="off">
      {preview.state === 'shown' ? (
        <ContentDisplay blocks={preview.blocks} />
      ) : (
        <p className="content-media" role="status">
          {t(errorMessageKey(preview.code))}
        </p>
      )}
    </div>
  );
}
