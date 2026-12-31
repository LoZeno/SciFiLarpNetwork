import type { FakeBreachAlert } from './fakeBreachAlerts';
import type { FakeBreachesOptions } from './fakeBreaches';
import type { FakeContact, Interruption } from './fakeContacts';
import type { FakeDatapad } from './fakeDatapads';
import type { FakeEncryptionOptions } from './fakeEncryption';
import type { FakeHackingChallengesOptions } from './fakeHackingChallenges';
import type { FakeCardsOptions } from './fakeCardIdentification';
import type { FakeItem } from './fakeItems';
import type { FakeMessage } from './fakeMailbox';
import type { FakeMedicalAnalysesOptions } from './fakeMedicalAnalyses';
import type { FakeNewsStory } from './fakeNews';
import type { FakeStorageItem } from './fakeStorage';
import type { FakeSubstance } from './fakeSubstances';
import type { FakeCharacterProduct } from './fakeCharacterProducts';
import type { FakeWorkbenchOptions } from './fakeWorkbench';
import type { SirenFeature } from './sirenResources';

/** A refusal the fake API answers with: an HTTP status and the stable error code in a Siren error entity. */
export interface FakeFailure {
  readonly status: number;
  readonly code: string;
}

/** An answer that never arrives, to show a loading state. */
export const pending = 'pending';

export type FakeAnswer<TSuccess> = TSuccess | FakeFailure | typeof pending;

export interface FakeNetwork {
  readonly code: string;
  readonly name: string;
  /** A theme kept on purpose; without one the network takes the theme chosen in the toolbar. */
  readonly theme?: string;
  /** Serves an uploaded background image for the network instead of its theme's background. */
  readonly backgroundImage?: boolean;
}

/**
 * The Siren API a story's screen talks to. Every part is optional; a missing part answers as a working server would.
 */
export interface FakeApiScenario {
  /** The device resource: its enabled networks, or `notRegistered` when the browser is not a registered device. */
  readonly device?: FakeAnswer<readonly FakeNetwork[] | 'notRegistered'>;
  /** The registration resource: a new device, or the name of the registered device, which lists `device`'s networks. */
  readonly registration?: FakeAnswer<'new' | { readonly deviceName: string }>;
  /** Registering the device with a registration code. */
  readonly register?: FakeAnswer<'registered'>;
  /** The device name the registration shows after `register` is refused, as if another tab registered it meanwhile. */
  readonly registeredMeanwhile?: string;
  /** Opening one network, which runs the server's device check. */
  readonly openNetwork?: FakeAnswer<'open'>;
  /** Signing in to a network with an access code, or with a username and password. */
  readonly signIn?: FakeAnswer<'signedIn'>;
  /** Creating sign-in credentials; `savedOnly` is the code of the refusal to sign the character in with them. */
  readonly createCredentials?: FakeAnswer<'signedIn' | { readonly savedOnly: string }>;
  /** The device's character session, which belongs to the first of `device`'s networks. */
  readonly session?: FakeAnswer<FakeCharacter>;
  /** Ending the device's character session, when a sign-in screen opens or the character signs out. */
  readonly endSession?: FakeAnswer<'ended'>;
  /** The contacts of the character's inbox; none when absent. Each time the story opens they start like this again. */
  readonly contacts?: FakeContactsScenario;
  /** The character's Storage on the network; empty when absent. Each time the story opens it starts like this again. */
  readonly storage?: FakeStorageScenario;
  /** The datapads of the event; none when absent. Each time the story opens they start like this again. */
  readonly datapads?: FakeDatapadsScenario;
  /** The items whose cards the character may scan; none when absent. */
  readonly items?: FakeItemsScenario;
  /** The substances whose cards the character may scan; none when absent. */
  readonly substances?: FakeSubstancesScenario;
  /** The samples the character may analyse, and the wait. */
  readonly medicalAnalyses?: FakeMedicalAnalysesScenario;
  /** The medical chemistry lab, and what a mix comes to there. */
  readonly medicalChemistryLab?: FakeWorkbenchScenario;
  /** The biochemistry lab, and what a mix comes to there. */
  readonly biochemistryLab?: FakeWorkbenchScenario;
  /** The technical workbench, and what a mix comes to there. */
  readonly technicalWorkbench?: FakeWorkbenchScenario;
  /** What the character made at every workbench; nothing when absent. */
  readonly products?: FakeProductsScenario;
  /** Encryption requests, and the character as a helper on the Computer. */
  readonly encryption?: FakeEncryptionScenario;
  /** The hacking challenges of the character. Each time the story opens they start like this again. */
  readonly hackingChallenges?: FakeHackingChallengesScenario;
  /** The hacking access of the networks, and their breach. Each time the story opens it starts like this again. */
  readonly breaches?: FakeBreachesScenario;
  /** The character's breach alerts, newest first; none when absent. Each time the story opens they start like this again. */
  readonly breachAlerts?: FakeBreachAlertsScenario;
  /** The character's mailbox; empty when absent. Each time the story opens it starts like this again. */
  readonly mailbox?: FakeMailboxScenario;
  /** The news of the network; none when absent. Each time the story opens it starts like this again. */
  readonly news?: FakeNewsScenario;
  /** What comes in while the story is open, once its play function calls `receiveArrivals` (SPEC-61). */
  readonly arrivals?: {
    readonly alerts?: readonly FakeBreachAlert[];
    readonly messages?: readonly FakeMessage[];
    readonly stories?: readonly FakeNewsStory[];
  };
  /**
   * What the server reports about itself on the About page: the version it says it runs, or `beforeAbout` for a
   * server built before the About page, whose version root has no About link.
   */
  readonly about?: FakeAnswer<{ readonly serverVersion: string }> | 'beforeAbout';
}

export interface FakeBreachAlertsScenario {
  readonly stored?: readonly FakeBreachAlert[];
  /** What happens to requests: `GET` or `POST /seen`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeContactsScenario {
  readonly stored?: readonly FakeContact[];
  /** The contacts as the story finds them when it opens one: changed on another device since the list was read. */
  readonly changedOnceOpened?: boolean;
  /** Keeps the list loading. */
  readonly pending?: boolean;
  /** What happens to requests, by method and path after the contacts address, such as `POST` or `DELETE /:id`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeDatapadsScenario {
  readonly stored?: readonly FakeDatapad[];
  /** The ids of the datapads, folders and files the character hacked before the story opens. */
  readonly hacked?: readonly string[];
  /** What happens to requests, by method and route after the datapads address, such as `POST /openings`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export type FakeItemsScenario = FakeCardsScenario<FakeItem>;

export interface FakeSubstancesScenario extends FakeCardsScenario<FakeSubstance> {
  /** The roles the character reads; those of Gives Chemical Identification when absent. */
  readonly readableRoles?: readonly FakeSubstance['role'][];
}

export interface FakeMedicalAnalysesScenario extends FakeMedicalAnalysesOptions {
  /** What happens to requests: `GET`, `POST /analyses`, `POST /scanned-analyses`, or `GET /analyses/:id`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeWorkbenchScenario extends FakeWorkbenchOptions {
  /** What happens to requests, such as `GET`, `POST /cards`, `POST /attempts` or `POST /attempts/:id/result`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeEncryptionScenario extends FakeEncryptionOptions {
  /** What happens to requests, by method and route after `/device`, such as `GET /computer`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeHackingChallengesScenario extends FakeHackingChallengesOptions {
  /** Keeps every answer to pressed keys from arriving. */
  readonly keysPending?: boolean;
  /** What happens to requests, by method and route after the challenges address, such as `POST /:id/keys`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeBreachesScenario extends FakeBreachesOptions {
  /** Keeps the answer to the hacking access from arriving. */
  readonly accessPending?: boolean;
  /** What happens to requests, by method and route after `/device`, such as `POST /hacking-access`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeProductsScenario {
  readonly stored?: readonly FakeCharacterProduct[];
  /** What happens to the first read of the list. */
  readonly interruption?: Interruption;
}

export interface FakeCardsScenario<Card> extends FakeCardsOptions<Card> {
  /** Answers every picture of these cards as if its file were missing. */
  readonly picturesMissing?: boolean;
  /** What happens to requests: `GET` for the screen, `POST /identifications` or `GET /identifications/:id`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeStorageScenario {
  /** The level of the Storage itself; not protected when absent. */
  readonly protectionLevel?: number;
  readonly stored?: readonly FakeStorageItem[];
  /** The items as the story finds them when it opens a file: changed on another device since the tree was read. */
  readonly changedOnceOpened?: boolean;
  /** What happens to requests, by method and route after the Storage address, such as `POST /files`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeMailboxScenario {
  /** The level of the inbox itself; not protected when absent. */
  readonly protectionLevel?: number;
  readonly messages?: readonly FakeMessage[];
  /** Keeps the mailbox loading. */
  readonly pending?: boolean;
  /** Refuses every request. */
  readonly failure?: FakeFailure;
  /** What happens to requests, by method and route after the mailbox address, such as `POST /sent`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeNewsScenario {
  readonly stories?: readonly FakeNewsStory[];
  /** Lets the character flag stories as fake (SPEC-71). */
  readonly cybersecurityLevel?: number;
  /** Ends a story as soon as it was opened and marked read. */
  readonly endsOnceRead?: boolean;
  /** Keeps the feed loading. */
  readonly pending?: boolean;
  /** Refuses every request. */
  readonly failure?: FakeFailure;
  /** What happens to requests, by method and route after the news address, such as `GET /:id`. */
  readonly interruptions?: Readonly<Record<string, Interruption>>;
}

export interface FakeCharacter {
  readonly title: string | null;
  readonly name: string;
  readonly inboxAddress?: string;
  /** The features the character may open; none when absent. */
  readonly features?: readonly SirenFeature[];
}

export function failure(status: number, code: string): FakeFailure {
  return { status, code };
}

export function isFailure(answer: unknown): answer is FakeFailure {
  return typeof answer === 'object' && answer !== null && 'status' in answer && 'code' in answer;
}
