import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { successNoticeDurationMs } from '../../src/hud/SuccessNotice';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { typedAddress } from '../../src/contacts/contacts';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { messages } from '../../src/i18n/messages';
import {
  contactsFeature,
  FakeContacts,
  sampleContact,
  type Interruption,
} from '../../stories/fakeApi/fakeContacts';
import { stubDeviceServer, type TestSession } from '../device/deviceTestServer';
import { holdBack, settle } from '../signedIn/openSignedIn';

const session: TestSession = {
  title: null,
  name: 'Kira',
  networkCode: 'public',
  inboxAddress: '#kira@public',
  features: [contactsFeature],
};
const zed = sampleContact({ contactId: 'contact-zed', name: 'Zed', address: '#zed@public' });

const texts = {
  staleEdit: 'This was changed on another device. Copy your text, then reload.',
  staleRemoval: 'This was changed on another device. Reload it and try again.',
  noInbox: 'This character has no inbox on this network.',
};

function openPage(contacts: FakeContacts, options: Partial<TestSession> = {}, locale = 'en') {
  window.localStorage.setItem('scifi-larp-network.locale', locale);
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [{ networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' }],
    session: { ...session, ...options },
    contacts,
  });
  render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={['/networks/public/contacts']}>
          <AppRouter />
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
  return requests;
}

async function press(name: string | RegExp) {
  fireEvent.click(await screen.findByRole('button', { name }));
}

function type(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label, { selector: 'input, textarea' }), {
    target: { value },
  });
}

async function valueOf(label: string) {
  return (await screen.findByLabelText<HTMLInputElement>(label)).value;
}

async function rows() {
  const buttons = await screen.findAllByRole('listitem');
  return buttons.map((row) => row.textContent);
}

/** Opens the form of the one stored contact. */
async function openEdit(contacts: FakeContacts, locale = 'en') {
  const requests = openPage(contacts, {}, locale);
  await press(/Vex/);
  await press(locale === 'en' ? 'Edit contact' : 'Modifica contatto');
  return requests;
}

async function openRemoval(contacts: FakeContacts, locale = 'en') {
  openPage(contacts, {}, locale);
  await press(/Vex/);
  await press(locale === 'en' ? 'Remove contact' : 'Elimina contatto');
}

async function openNew(contacts: FakeContacts) {
  openPage(contacts);
  await press('Add contact');
  type('Name', 'Vex');
  type('Address', '#vex@public');
}

function namesOf(contacts: FakeContacts) {
  return contacts.contacts.map((contact) => contact.name);
}

/** Waits until the failure of a lost request is shown and the form can be used again. */
async function seeFailure() {
  await screen.findByRole('alert');
}

describe('Contacts page (WEBFORM-34)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  describe('list', () => {
    it('shows name, address and the first line of the notes', async () => {
      openPage(new FakeContacts([sampleContact({ notes: '**Owes** me\nSince spring' })]));

      expect(await rows()).toEqual(['Vex#vex@publicOwes me']);
    });

    it.each([
      ['en', 'You have no contacts yet.'],
      ['it', 'Non hai ancora nessun contatto.'],
    ])('says when there are none (%s)', async (locale, text) => {
      openPage(new FakeContacts(), {}, locale);

      expect(await screen.findByText(text)).toBeDefined();
    });

    it.each(['ZE', '#zed@', 'spring'])('finds a contact by %s', async (search) => {
      openPage(new FakeContacts([sampleContact(), { ...zed, notes: 'Since Spring' }]));
      await screen.findByLabelText('Search contacts');
      type('Search contacts', search);

      expect((await rows()).map((row) => row?.slice(0, 3))).toEqual(['Zed']);
    });

    it('has Add contact below the contacts', async () => {
      openPage(new FakeContacts([zed]));
      const row = await screen.findByRole('button', { name: /Zed/ });
      const add = screen.getByRole('button', { name: 'Add contact' });

      expect(row.compareDocumentPosition(add)).toBe(Node.DOCUMENT_POSITION_FOLLOWING);
    });

    it('shows the results of a new search from the top', async () => {
      openPage(new FakeContacts([sampleContact(), zed]));
      const list = await screen.findByRole('list');
      list.scrollTop = 50;
      type('Search contacts', '#');

      expect(screen.getByRole('list').scrollTop).toBe(0);
    });

    it('says when the search finds nothing', async () => {
      openPage(new FakeContacts([zed]));
      await screen.findByLabelText('Search contacts');
      type('Search contacts', 'nobody');

      expect(screen.getByText('No results found.')).toBeDefined();
    });

    it('has no Back link, because the Navigation pane goes home', async () => {
      openPage(new FakeContacts());
      await screen.findByText('You have no contacts yet.');

      expect(screen.queryByRole('link', { name: 'Back' })).toBeNull();
    });
  });

  describe('without an open inbox', () => {
    it.each([
      ['en', texts.noInbox],
      ['it', 'Questo personaggio non ha una casella in questa rete.'],
    ])('says so (%s)', async (locale, text) => {
      openPage(new FakeContacts(), { features: [] }, locale);

      expect(await screen.findByText(text)).toBeDefined();
    });

    it('says so when the inbox was closed during the session', async () => {
      openPage(new FakeContacts().interrupt('GET', { status: 409, code: 'errors.noSenderInbox' }));

      expect(await screen.findByText(texts.noInbox)).toBeDefined();
    });

    it('says so when saving, and keeps the typed text', async () => {
      await openNew(
        new FakeContacts().interrupt('POST', { status: 409, code: 'errors.noSenderInbox' }),
      );
      await press('Save');
      await screen.findByText(texts.noInbox);

      expect(await valueOf('Name')).toBe('Vex');
    });
  });

  describe('details', () => {
    it('shows the formatted notes', async () => {
      openPage(new FakeContacts([sampleContact({ notes: '## Debts' })]));
      await press(/Vex/);

      expect(await screen.findByRole('heading', { name: 'Debts' })).toBeDefined();
    });

    it('goes back to the list from a contact that is gone', async () => {
      openPage(
        new FakeContacts([sampleContact()]).interrupt('GET /:id', {
          status: 404,
          code: 'errors.notFound',
        }),
      );
      await press(/Vex/);
      await press('Close');

      expect(await screen.findByRole('button', { name: 'Add contact' })).toBeDefined();
    });
  });

  describe('adding', () => {
    it('saves the typed contact', async () => {
      const contacts = new FakeContacts();
      await openNew(contacts);
      type('Notes', 'Owes me');
      await press('Save');
      await screen.findByRole('heading', { name: 'Vex' });

      expect(contacts.contacts).toMatchObject([
        { name: 'Vex', address: '#vex@public', notes: 'Owes me' },
      ]);
    });

    it.each([
      ['errors.invalidName', 'Enter a name of 1 to 64 characters.'],
      ['errors.invalidContactAddress', 'Write the address as #account@network, without spaces.'],
      [
        'errors.invalidNotes',
        'Notes can be up to 2,000 characters, with no hidden null characters.',
      ],
      ['errors.contactAlreadyExists', 'This address is already in your contacts.'],
      ['errors.tooManyContacts', 'You already have 200 contacts. Remove one to add another.'],
      [
        'errors.requestIdInUse',
        'This was already saved with different content. Your text is kept: check it and try again.',
      ],
    ])('explains %s', async (code, text) => {
      await openNew(new FakeContacts().interrupt('POST', { status: 400, code }));
      await press('Save');

      expect(await screen.findByText(text)).toBeDefined();
    });

    it('saves nothing when cancelled', async () => {
      const contacts = new FakeContacts();
      await openNew(contacts);
      await press('Cancel');
      await screen.findByText('You have no contacts yet.');

      expect(contacts.contacts).toEqual([]);
    });

    it('goes to sign-in when the session has ended', async () => {
      await openNew(
        new FakeContacts().interrupt('POST', { status: 401, code: 'errors.characterSessionEnded' }),
      );
      await press('Save');

      expect(await screen.findByText('Your session has ended. Sign in again.')).toBeDefined();
    });
  });

  describe('address field', () => {
    it.each([
      ['en', 'Add contact', '#account@network'],
      ['it', 'Aggiungi contatto', '#account@rete'],
    ])('shows how an address looks (%s)', async (locale, add, placeholder) => {
      openPage(new FakeContacts(), {}, locale);
      await press(add);

      expect(await screen.findByPlaceholderText(placeholder)).toBeDefined();
    });

    it.each([
      ['the first key press', 'v', '#v'],
      ['a typed #', '#', '#'],
      ['a pasted address', '#vex@public', '#vex@public'],
      ['an address without a # put over the whole field', 'zed@public', '#zed@public'],
      ['an address pasted after the #', '##vex@public', '#vex@public'],
      ['an address pasted with a space before it', ' #vex@public', '#vex@public'],
      ['an emptied field', '', ''],
      ['later typing', '#ve', '#ve'],
    ])('after %s', (_case, typed, expected) => {
      expect(typedAddress(typed)).toBe(expected);
    });
  });

  describe('editing', () => {
    it('saves the changed text', async () => {
      const contacts = new FakeContacts([sampleContact()]);
      await openEdit(contacts);
      type('Name', 'Vexis');
      await press('Save');
      await screen.findByRole('heading', { name: 'Vexis' });

      expect(namesOf(contacts)).toEqual(['Vexis']);
    });

    it('shows no form with the old text while a saved contact is read again after a failure', async () => {
      const contacts = new FakeContacts([sampleContact()]);
      await openEdit(contacts);
      type('Name', 'Vexis');
      contacts.interrupt('GET /:id', { status: 500, code: 'errors.requestFailed' });
      await press('Save');
      await press('Retry');

      expect(screen.queryByLabelText('Name')).toBeNull();
    });

    it('shows the details at once when cancelled, without waiting for the server', async () => {
      await openEdit(new FakeContacts([sampleContact()]));
      type('Name', 'Vexis');
      holdBack('GET', '/contacts/');
      await press('Cancel');

      expect(screen.queryByRole('heading', { name: 'Vex' })).not.toBeNull();
    });

    it('shows a loading sign while the contact is being saved', async () => {
      await openEdit(new FakeContacts([sampleContact()]));
      type('Name', 'Vexis');
      holdBack('PUT', '/contacts/');
      await press('Save');

      expect(document.querySelector('.front-layers [role="status"]')?.textContent).toBe('Loading…');
    });

    it('keeps the loading sign until the saved contact has been read again', async () => {
      const contacts = new FakeContacts([sampleContact()]);
      await openEdit(contacts);
      type('Name', 'Vexis');
      holdBack('GET', '/contacts/');
      await press('Save');
      await waitFor(() => expect(namesOf(contacts)).toEqual(['Vexis']));
      await settle();

      expect(document.querySelector('.front-layers [role="status"]')?.textContent).toBe('Loading…');
    });

    it('does not send an address the player did not change', async () => {
      const requests = await openEdit(new FakeContacts([sampleContact()]));
      type('Name', 'Vexis');
      await press('Save');
      await screen.findByRole('heading', { name: 'Vexis' });

      expect(requests.find((request) => request.method === 'PUT')?.body).not.toHaveProperty(
        'address',
      );
    });

    it('sends a changed address', async () => {
      const contacts = new FakeContacts([sampleContact()]);
      await openEdit(contacts);
      type('Address', '#vex2@public');
      await press('Save');
      await screen.findByText(/^Address: #vex2@public/);

      expect(contacts.contacts[0]?.address).toBe('#vex2@public');
    });

    async function editStale(locale = 'en') {
      const contacts = new FakeContacts([sampleContact()]);
      await openEdit(contacts, locale);
      contacts.changeElsewhere(() => [sampleContact({ name: 'Theirs', version: 2 })]);
      type(locale === 'en' ? 'Name' : 'Nome', 'Mine');
      await press(locale === 'en' ? 'Save' : 'Salva');
      return contacts;
    }

    it.each([
      ['en', texts.staleEdit],
      ['it', 'È stato modificato su un altro dispositivo. Copia il tuo testo, poi ricarica.'],
    ])('explains a change on another device (%s)', async (locale, text) => {
      await editStale(locale);

      expect(await screen.findByText(text)).toBeDefined();
    });

    it('keeps the typed text after a change on another device', async () => {
      await editStale();
      await screen.findByText(texts.staleEdit);

      expect(await valueOf('Name')).toBe('Mine');
    });

    it('overwrites nothing after a change on another device', async () => {
      const contacts = await editStale();
      await screen.findByText(texts.staleEdit);

      expect(namesOf(contacts)).toEqual(['Theirs']);
    });

    it('reads the contact again on Reload', async () => {
      await editStale();
      await press('Reload');

      expect(await screen.findByDisplayValue('Theirs')).toBeDefined();
    });
  });

  describe('removing', () => {
    it('asks first', async () => {
      const contacts = new FakeContacts([sampleContact()]);
      await openRemoval(contacts);
      await screen.findByText('Remove this contact? Its name, address and notes are deleted.');

      expect(contacts.contacts).toHaveLength(1);
    });

    it('removes only that contact', async () => {
      const contacts = new FakeContacts([sampleContact(), zed]);
      await openRemoval(contacts);
      await press('Remove contact');
      await screen.findByText('The contact was removed.');

      expect(namesOf(contacts)).toEqual(['Zed']);
    });

    it('closes the removed notice by itself after a while', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      try {
        await openRemoval(new FakeContacts([sampleContact(), zed]));
        await press('Remove contact');
        await screen.findByText('The contact was removed.');
        await act(async () => {
          await vi.advanceTimersByTimeAsync(successNoticeDurationMs);
        });

        expect(screen.queryByText('The contact was removed.')).toBeNull();
      } finally {
        vi.useRealTimers();
      }
    });

    it('never shows the old list with the message', async () => {
      await openRemoval(new FakeContacts([sampleContact()]));
      const shown: string[] = [];
      const observer = new MutationObserver(() => shown.push(document.body.textContent ?? ''));
      observer.observe(document.body, { childList: true, subtree: true, characterData: true });
      await press('Remove contact');
      await screen.findByText('You have no contacts yet.');
      observer.disconnect();

      expect(shown.filter((text) => text.includes('was removed') && text.includes('Vex'))).toEqual(
        [],
      );
    });

    it('keeps the contact when cancelled', async () => {
      const contacts = new FakeContacts([sampleContact()]);
      await openRemoval(contacts);
      await press('Cancel');
      await screen.findByRole('button', { name: 'Edit contact' });

      expect(contacts.contacts).toHaveLength(1);
    });

    async function removeStale(locale = 'en') {
      const contacts = new FakeContacts([sampleContact()]);
      await openRemoval(contacts, locale);
      contacts.changeElsewhere(() => [sampleContact({ name: 'Theirs', version: 2 })]);
      await press(locale === 'en' ? 'Remove contact' : 'Elimina contatto');
      return contacts;
    }

    it.each([
      ['en', texts.staleRemoval],
      ['it', 'È stato modificato su un altro dispositivo. Ricaricalo e riprova.'],
    ])('explains a change on another device (%s)', async (locale, text) => {
      await removeStale(locale);

      expect(await screen.findByText(text)).toBeDefined();
    });

    it('shows the changed contact on Reload', async () => {
      await removeStale();
      await press('Reload');

      expect(await screen.findByRole('heading', { name: 'Theirs' })).toBeDefined();
    });

    it.each([
      ['Escape', () => fireEvent.keyDown(document.body, { key: 'Escape' })],
      ['a click beside the message', () => fireEvent.click(screen.getAllByRole('dialog').at(-1)!)],
    ])('shows the changed contact when the refusal is closed by %s', async (_way, close) => {
      await removeStale();
      await screen.findByText(texts.staleRemoval);
      close();

      expect(await screen.findByRole('heading', { name: 'Theirs' })).toBeDefined();
    });
  });

  describe('after a lost reply', () => {
    const losses: readonly Interruption[] = ['answerLost', 'requestLost'];

    it('says that saving failed', async () => {
      await openNew(new FakeContacts().interrupt('POST', 'answerLost'));
      await press('Save');

      expect(await screen.findByText(messages.en['errors.requestFailed'])).toBeDefined();
    });

    it.each(losses)('saves a new contact once when saved again unchanged (%s)', async (loss) => {
      const contacts = new FakeContacts().interrupt('POST', loss);
      await openNew(contacts);
      await press('Save');
      await seeFailure();
      await press('Save');
      await screen.findByRole('heading', { name: 'Vex' });

      expect(contacts.contacts).toHaveLength(1);
    });

    it.each(losses)('saves the changed text of a new contact once (%s)', async (loss) => {
      const contacts = new FakeContacts().interrupt('POST', loss);
      await openNew(contacts);
      await press('Save');
      await seeFailure();
      type('Name', 'Vexis');
      type('Address', '#vexis@public');
      await press('Save');
      await screen.findByRole('heading', { name: 'Vexis' });

      expect(contacts.contacts).toMatchObject([{ name: 'Vexis', address: '#vexis@public' }]);
    });

    it.each(losses)('saves the changed text of an edited contact (%s)', async (loss) => {
      const contacts = new FakeContacts([sampleContact()]).interrupt('PUT /:id', loss);
      await openEdit(contacts);
      type('Name', 'Vexis');
      await press('Save');
      await seeFailure();
      type('Name', 'Vexis the second');
      await press('Save');
      await screen.findByRole('heading', { name: 'Vexis the second' });

      expect(namesOf(contacts)).toEqual(['Vexis the second']);
    });

    it('puts back an address the lost edit had changed', async () => {
      const contacts = new FakeContacts([sampleContact()]).interrupt('PUT /:id', 'answerLost');
      await openEdit(contacts);
      type('Address', '#vex2@public');
      await press('Save');
      await seeFailure();
      type('Address', '#vex@public');
      await press('Save');
      await screen.findByRole('button', { name: 'Edit contact' });

      expect(contacts.contacts[0]?.address).toBe('#vex@public');
    });

    it('opens the contact a lost add had saved, on Reload', async () => {
      const contacts = new FakeContacts().interrupt('POST', 'answerLost');
      await openNew(contacts);
      await press('Save');
      await seeFailure();
      contacts.changeElsewhere(([added]) => [{ ...added!, name: 'Theirs', version: 2 }]);
      type('Name', 'Vexis');
      await press('Save');
      await press('Reload');

      expect(await screen.findByRole('heading', { name: 'Theirs' })).toBeDefined();
    });

    /** Loses the answer to an edit of the address. */
    async function loseAnAddressEdit(contacts: FakeContacts, address: string) {
      const requests = await openEdit(contacts);
      type('Address', address);
      await press('Save');
      await seeFailure();
      return requests;
    }

    it('sends the lost address again when another device has changed it since', async () => {
      const contacts = new FakeContacts([sampleContact()]).interrupt('PUT /:id', 'answerLost');
      await loseAnAddressEdit(contacts, '#vex2@public');
      contacts.changeElsewhere(([saved]) => [{ ...saved!, address: '#vex3@public', version: 3 }]);
      await press('Cancel');
      await press('Edit contact');
      type('Address', '#vex2@public');
      await press('Save');
      await screen.findByRole('button', { name: 'Edit contact' });

      expect(contacts.contacts[0]?.address).toBe('#vex2@public');
    });

    it('does not send the address the lost edit had saved in another spelling', async () => {
      const contacts = new FakeContacts([sampleContact()]).interrupt('PUT /:id', 'answerLost');
      const requests = await loseAnAddressEdit(contacts, '#VEX2@Public');
      await press('Cancel');
      await press('Edit contact');
      type('Name', 'Vexis');
      await press('Save');
      await screen.findByRole('heading', { name: 'Vexis' });

      expect(
        requests.filter((request) => request.method === 'PUT').at(-1)?.body,
      ).not.toHaveProperty('address');
    });

    it('tries again when closing the lost request also failed', async () => {
      const contacts = new FakeContacts()
        .interrupt('POST', 'answerLost')
        .interrupt('POST /closed-requests', 'requestLost');
      await openNew(contacts);
      await press('Save');
      await seeFailure();
      type('Name', 'Vexis');
      await press('Save');
      await waitFor(() => expect(screen.getByLabelText('Name')).toHaveProperty('disabled', false));
      await seeFailure();
      await press('Save');
      await screen.findByRole('heading', { name: 'Vexis' });

      expect(namesOf(contacts)).toEqual(['Vexis']);
    });

    it('does not turn the next new contact into an edit of a cancelled one', async () => {
      const contacts = new FakeContacts().interrupt('POST', 'answerLost');
      await openNew(contacts);
      await press('Save');
      await seeFailure();
      await press('Cancel');
      await press('Add contact');
      type('Name', 'Zed');
      type('Address', '#zed@public');
      await press('Save');
      await screen.findByRole('heading', { name: 'Zed' });

      expect(namesOf(contacts)).toEqual(['Vex', 'Zed']);
    });

    it('removes a contact when asked again', async () => {
      const contacts = new FakeContacts([sampleContact()]).interrupt('DELETE /:id', 'answerLost');
      await openRemoval(contacts);
      await press('Remove contact');
      await screen.findAllByRole('alert');
      await press('Remove contact');

      expect(await screen.findByText('The contact was removed.')).toBeDefined();
    });

    it('says that the contact was removed when the player edits it instead', async () => {
      const contacts = new FakeContacts([sampleContact()]).interrupt('DELETE /:id', 'answerLost');
      await openRemoval(contacts);
      await press('Remove contact');
      await waitFor(() => expect(screen.getAllByRole('alert')).toHaveLength(2));
      await press('Cancel');
      await press('Edit contact');
      type('Name', 'Vexis');
      await press('Save');

      expect(await screen.findByText('The contact was removed.')).toBeDefined();
    });

    it('removes a contact whose own lost edit had been saved', async () => {
      const contacts = new FakeContacts([sampleContact()]).interrupt('PUT /:id', 'answerLost');
      await openEdit(contacts);
      type('Name', 'Vexis');
      await press('Save');
      await seeFailure();
      await press('Cancel');
      await press('Remove contact');
      await press('Remove contact');
      await screen.findByText('The contact was removed.');

      expect(contacts.contacts).toEqual([]);
    });
  });
});
