import type { Decorator, Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, within } from 'storybook/test';
import { HudButton } from '../../src/hud/HudButton';
import { HudField } from '../../src/hud/HudField';
import { StatusMessage } from '../../src/hud/StatusMessage';
import { TitledPanel } from '../../src/hud/TitledPanel';
import { networkTheme } from '../../src/themes/networkThemes';
import { storyThemeName } from '../support/playerStory';
import './frameGallery.css';

/** Shows the frames in the toolbar's theme, resolved as the application resolves a network's theme. */
const inChosenTheme: Decorator = (Story, context) => (
  <div className="frame-gallery" data-theme={networkTheme(storyThemeName(context.globals)).name}>
    <Story />
  </div>
);

const meta = {
  title: 'HUD/Frames',
  decorators: [inChosenTheme],
} satisfies Meta;

export default meta;
type Story = StoryObj<typeof meta>;

async function expectShown(context: StoryContext, text: string) {
  await expect(await within(context.canvasElement).findByText(text)).toBeVisible();
}

function Buttons() {
  return (
    <div className="frame-gallery-row">
      <HudButton variant="main">Sign in</HudButton>
      <HudButton>Scan access card</HudButton>
    </div>
  );
}

const showsButtons = (context: StoryContext) => expectShown(context, 'Scan access card');

export const Panels: Story = {
  render: () => (
    <div className="frame-gallery-row">
      <div className="hud-panel hud-cut hud-frame frame-gallery-item">
        <h2>Cut-corner panel</h2>
        <p>Text on the panel fill, with muted text below.</p>
        <p className="device-hint">Muted text</p>
      </div>
      <div className="frame-gallery-item">
        <TitledPanel title="Title tab">
          <p>A panel with a title tab.</p>
        </TitledPanel>
      </div>
      <div className="hud-brackets hud-frame">
        <div className="hud-panel hud-inset hud-cut hud-frame">
          <p>Corner brackets around an inset frame.</p>
        </div>
      </div>
      <div className="network-bar hud-main-frame hud-cut hud-frame frame-gallery-item">
        <h2>Base-filled frame</h2>
      </div>
    </div>
  ),
  play: (context) => expectShown(context, 'Cut-corner panel'),
};

export const Trims: Story = {
  render: () => (
    <div className="frame-gallery-item">
      <div className="hud-ticks" />
      <div className="frame-gallery-row">
        <span className="hud-stripes" />
      </div>
      <p>Tick and stripe trims</p>
    </div>
  ),
  play: (context) => expectShown(context, 'Tick and stripe trims'),
};

export const StatusMessages: Story = {
  render: () => (
    <div className="frame-gallery-item hud-stack">
      <StatusMessage kind="error">
        <p>This access code is not recognised.</p>
      </StatusMessage>
      <StatusMessage kind="warning">
        <p>Your session has ended. Sign in again.</p>
      </StatusMessage>
      <StatusMessage kind="success">
        <p>This device is registered.</p>
      </StatusMessage>
    </div>
  ),
  play: (context) => expectShown(context, 'This device is registered.'),
};

export const ButtonsAtRest: Story = { render: Buttons, play: showsButtons };

export const ButtonsHovered: Story = {
  render: Buttons,
  parameters: { pseudo: { hover: ['button'] } },
  play: showsButtons,
};

export const ButtonsFocused: Story = {
  render: Buttons,
  parameters: { pseudo: { focusVisible: ['button'] } },
  play: showsButtons,
};

export const ButtonsPressed: Story = {
  render: Buttons,
  parameters: { pseudo: { active: ['button'] } },
  play: showsButtons,
};

export const ButtonsFocusedAndPressed: Story = {
  render: Buttons,
  parameters: { pseudo: { focusVisible: ['button'], active: ['button'] } },
  play: showsButtons,
};

export const ButtonsDisabled: Story = {
  render: () => (
    <div className="frame-gallery-row">
      <HudButton variant="main" disabled>
        Sign in
      </HudButton>
      <HudButton disabled>Scan access card</HudButton>
    </div>
  ),
  play: showsButtons,
};

function Field({ disabled = false }: { readonly disabled?: boolean }) {
  return (
    <div className="frame-gallery-item">
      <HudField label="Access code">
        <input defaultValue="QX7-41P" disabled={disabled} />
      </HudField>
    </div>
  );
}

const showsField = (context: StoryContext) => expectShown(context, 'Access code');

export const FieldAtRest: Story = { render: () => <Field />, play: showsField };

export const FieldFocused: Story = {
  render: () => <Field />,
  parameters: { pseudo: { focusWithin: ['.hud-field'] } },
  play: showsField,
};

export const FieldDisabled: Story = { render: () => <Field disabled />, play: showsField };
