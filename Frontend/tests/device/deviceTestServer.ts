import { vi } from 'vitest';
import {
  aboutApiPath,
  aboutResource,
  apiRoot,
  apiRootPath,
  apiVersionPath,
  characterSessionResource,
  devicePath,
  deviceResource,
  errorResponse,
  networkResource,
  registrationPath,
  registrationResource,
  sessionPath,
  signInCredentialsResource,
  sirenResponse,
  versionRoot,
  versionRootBeforeAbout,
  type SirenCharacterSession,
  type SirenNetwork,
} from '../../stories/fakeApi/sirenResources';
import { breachAlertsPath, type FakeBreachAlerts } from '../../stories/fakeApi/fakeBreachAlerts';
import { FakeBreaches } from '../../stories/fakeApi/fakeBreaches';
import { contactsPath, type FakeContacts } from '../../stories/fakeApi/fakeContacts';
import {
  characterProductsPath,
  type FakeCharacterProducts,
} from '../../stories/fakeApi/fakeCharacterProducts';
import type { FakeWorkbench } from '../../stories/fakeApi/fakeWorkbench';
import type { FakeDatapads } from '../../stories/fakeApi/fakeDatapads';
import type { FakeEncryption } from '../../stories/fakeApi/fakeEncryption';
import {
  hackingChallengesPath,
  type FakeHackingChallenges,
} from '../../stories/fakeApi/fakeHackingChallenges';
import { itemIdentificationPath, type FakeItems } from '../../stories/fakeApi/fakeItems';
import { mailboxPath, type FakeMailbox } from '../../stories/fakeApi/fakeMailbox';
import {
  medicalAnalysisPath,
  type FakeMedicalAnalyses,
} from '../../stories/fakeApi/fakeMedicalAnalyses';
import { newsPath, type FakeNews } from '../../stories/fakeApi/fakeNews';
import { storagePath, type FakeStorage } from '../../stories/fakeApi/fakeStorage';
import {
  substanceIdentificationPath,
  type FakeSubstances,
} from '../../stories/fakeApi/fakeSubstances';

export interface TestNetwork {
  readonly networkId: string;
  readonly name: string;
  readonly theme: string;
  readonly code?: string;
  readonly backgroundImageUrl?: string;
}

type TestError = { readonly status: number; readonly code: string } | null;

export interface TestServerOptions {
  readonly registered?: boolean;
  readonly networks?: readonly TestNetwork[];
  readonly device?: { readonly name: string } | null;
  readonly submitError?: { readonly status: number; readonly code: string } | null;
  /** Answers the registration read with this error instead. */
  readonly registrationError?: { readonly status: number; readonly code: string } | null;
  /** The device the registration read shows after a refused submit, as if another tab registered it meanwhile. */
  readonly deviceAfterSubmitError?: { readonly name: string } | null;
  /** The enabled networks the device resource lists; defaults to the sample networks. */
  readonly deviceNetworks?: readonly TestNetwork[];
  /** Answers the device resource with this error instead. */
  readonly deviceError?: TestError;
  /** Answers requests that open a network with this error instead. */
  readonly openNetworkError?: TestError;
  /** How many requests that open a network get `openNetworkError` before the rest succeed; all of them when absent. */
  readonly openNetworkFailures?: number;
  /** Answers sign-in with this error instead of signing in. */
  readonly signInError?: TestError;
  /** Answers creating credentials with this error instead of saving them. */
  readonly createCredentialsError?: TestError;
  /** The refusal to sign the character in with the credentials it just created; none when absent. */
  readonly createdSignInRefusal?: string;
  /** The character session the device reads; none when absent, so reading it answers that it has ended. */
  readonly session?: TestSession;
  /** Answers reading the character session with this error instead. */
  readonly sessionError?: TestError;
  /** Answers ending the character session with this error instead. */
  readonly endSessionError?: TestError;
  /** How many requests that end the session get `endSessionError` before the rest succeed; all of them when absent. */
  readonly endSessionFailures?: number;
  /** The contacts of the signed-in character. */
  readonly contacts?: FakeContacts;
  /** The Storage of the signed-in character on the signed-in network. */
  readonly storage?: FakeStorage;
  /** The mailbox of the signed-in character on the signed-in network. */
  readonly mailbox?: FakeMailbox;
  /** Encryption requests, and the Computer of the signed-in character. */
  readonly encryption?: FakeEncryption;
  /** The datapads the signed-in character may open. */
  readonly datapads?: FakeDatapads;
  /** The hacking challenges of the signed-in character. */
  readonly hackingChallenges?: FakeHackingChallenges;
  /** The hacking access of the networks, and their breach; nobody hacks when absent. */
  readonly breaches?: FakeBreaches;
  /** The breach alerts of the signed-in character. */
  readonly breachAlerts?: FakeBreachAlerts;
  /** The items whose cards the signed-in character may scan. */
  readonly items?: FakeItems;
  /** The substances whose cards the signed-in character may scan. */
  readonly substances?: FakeSubstances;
  /** The medical analyses of the signed-in character. */
  readonly medicalAnalyses?: FakeMedicalAnalyses;
  /** The workbenches, as they are for the signed-in character. */
  readonly workbenches?: readonly FakeWorkbench[];
  /** What the signed-in character made at every workbench. */
  readonly products?: FakeCharacterProducts;
  /** The news of the signed-in network. */
  readonly news?: FakeNews;
  /** The version the server reports on the About page; the sample one when absent. */
  readonly serverVersion?: string;
  /** Answers reading the server's About resource with this error instead. */
  readonly aboutError?: TestError;
  /** Answers as a server built before the About page, whose version root has no About link. */
  readonly serverBeforeAbout?: boolean;
}

export type TestSession = SirenCharacterSession;

export interface RecordedRequest {
  readonly method: string;
  readonly path: string;
  readonly authorization: string | null;
  readonly body: unknown;
}

export const sampleNetworks: readonly TestNetwork[] = [
  { networkId: 'n-default', name: 'Public Net', theme: 'blue' },
  { networkId: 'n-alpha', name: 'Alpha Group', theme: 'red' },
];

function sirenNetwork(network: TestNetwork): SirenNetwork {
  return {
    networkId: network.networkId,
    code: network.code ?? network.networkId,
    name: network.name,
    theme: network.theme,
    ...(network.backgroundImageUrl === undefined
      ? {}
      : { backgroundImageHref: network.backgroundImageUrl }),
  };
}

const networkPathPattern = /^\/api\/v1\/device\/networks\/([^/]+)$/;
const signInPathPattern = /^\/api\/v1\/device\/networks\/([^/]+)\/sign-in$/;

const credentialsPathPattern = /^\/api\/v1\/device\/networks\/[^/]+\/credentials$/;

function createCredentials(options: TestServerOptions): Response {
  return options.createCredentialsError
    ? errorResponse(options.createCredentialsError.status, options.createCredentialsError.code)
    : sirenResponse(signInCredentialsResource(options.createdSignInRefusal ?? null), 201);
}

function deviceNetworksOf(options: TestServerOptions): readonly TestNetwork[] {
  return options.deviceNetworks ?? sampleNetworks;
}

function signIn(path: string, options: TestServerOptions): Response | null {
  const networkId = signInPathPattern.exec(path)?.[1];
  if (networkId === undefined) {
    return null;
  }
  if (options.signInError) {
    return errorResponse(options.signInError.status, options.signInError.code);
  }
  const network = deviceNetworksOf(options).find((candidate) => candidate.networkId === networkId);
  return sirenResponse(
    characterSessionResource({
      title: null,
      name: 'Kira',
      networkCode: network?.code ?? networkId,
    }),
    201,
  );
}

/** Ending the session is remembered until the next sign-in, as the server does. */
interface SessionMemory {
  ended: boolean;
  endFailuresLeft: number;
}

function endSession(options: TestServerOptions, memory: SessionMemory): Response {
  if (options.endSessionError && memory.endFailuresLeft > 0) {
    memory.endFailuresLeft -= 1;
    return errorResponse(options.endSessionError.status, options.endSessionError.code);
  }
  memory.ended = true;
  return new Response(null, { status: 204 });
}

function characterSession(
  method: string,
  options: TestServerOptions,
  memory: SessionMemory,
): Response {
  if (method === 'DELETE') {
    return endSession(options, memory);
  }
  if (options.sessionError) {
    return errorResponse(options.sessionError.status, options.sessionError.code);
  }
  return options.session === undefined || memory.ended
    ? errorResponse(401, 'errors.characterSessionEnded')
    : sirenResponse(characterSessionResource(options.session));
}

function openNetwork(
  method: string,
  path: string,
  options: TestServerOptions,
  takeFailure: () => boolean,
  memory: SessionMemory,
): Response {
  if (options.registered !== true) {
    return errorResponse(403, 'errors.deviceNotRegistered');
  }
  if (method === 'POST') {
    memory.ended = false;
  }
  if (method === 'POST' && credentialsPathPattern.test(path)) {
    return createCredentials(options);
  }
  if (method === 'POST') {
    const signedIn = signIn(path, options);
    if (signedIn !== null) {
      return signedIn;
    }
  }
  if (path === sessionPath) {
    return characterSession(method, options, memory);
  }
  const networkId = networkPathPattern.exec(path)?.[1];
  if (method !== 'GET' || networkId === undefined) {
    return errorResponse(404, 'errors.notFound');
  }
  if (options.openNetworkError && takeFailure()) {
    return errorResponse(options.openNetworkError.status, options.openNetworkError.code);
  }
  const network = deviceNetworksOf(options).find((candidate) => candidate.networkId === networkId);
  return network === undefined
    ? errorResponse(403, 'errors.deviceNetworkNotAllowed')
    : sirenResponse(networkResource(network));
}

function readDevice(options: TestServerOptions): Response {
  if (options.registered !== true) {
    return errorResponse(403, 'errors.deviceNotRegistered');
  }
  return options.deviceError
    ? errorResponse(options.deviceError.status, options.deviceError.code)
    : sirenResponse(deviceResource(deviceNetworksOf(options).map(sirenNetwork)));
}

/** Stubs `fetch` with a small in-memory backend and records every request it receives. */
export function stubDeviceServer(options: TestServerOptions = {}): RecordedRequest[] {
  const requests: RecordedRequest[] = [];
  const breaches = options.breaches ?? new FakeBreaches();
  const registrationNetworks = (options.networks ?? sampleNetworks).map(sirenNetwork);
  let device = options.device ?? null;
  const memory: SessionMemory = {
    ended: false,
    endFailuresLeft: options.endSessionFailures ?? Number.POSITIVE_INFINITY,
  };
  let openFailuresLeft = options.openNetworkFailures ?? Number.POSITIVE_INFINITY;
  const takeOpenFailure = () => {
    if (openFailuresLeft <= 0) {
      return false;
    }
    openFailuresLeft -= 1;
    return true;
  };
  vi.stubGlobal(
    'fetch',
    vi.fn<typeof fetch>(async (input, init) => {
      const url = new URL(input instanceof Request ? input.url : String(input));
      const method = (init?.method ?? 'GET').toUpperCase();
      const headers = new Headers(init?.headers);
      const body = typeof init?.body === 'string' ? (JSON.parse(init.body) as unknown) : null;
      requests.push({
        method,
        path: url.pathname,
        authorization: headers.get('Authorization'),
        body,
      });

      if (options.breachAlerts !== undefined && url.pathname.startsWith(breachAlertsPath)) {
        return options.breachAlerts.answer(method, url.pathname, body);
      }
      if (breaches.handles(url.pathname)) {
        return breaches.answer(method, url, body);
      }
      if (`${method} ${url.pathname}` === `DELETE ${sessionPath}`) {
        breaches.end();
      }
      if (options.contacts !== undefined && url.pathname.startsWith(contactsPath)) {
        return options.contacts.answer(method, url.pathname, body);
      }
      if (options.mailbox !== undefined && url.pathname.startsWith(mailboxPath)) {
        return options.mailbox.answer(method, url, body);
      }
      if (options.news !== undefined && url.pathname.startsWith(newsPath)) {
        return options.news.answer(method, url.pathname, body);
      }
      if (options.datapads?.handles(url.pathname) === true) {
        return options.datapads.answer(method, url.pathname, body);
      }
      if (
        options.hackingChallenges !== undefined &&
        url.pathname.startsWith(hackingChallengesPath)
      ) {
        return options.hackingChallenges.answer(method, url.pathname, body);
      }
      if (options.items !== undefined && url.pathname.startsWith(itemIdentificationPath)) {
        return options.items.answer(method, url.pathname, body);
      }
      if (
        options.substances !== undefined &&
        url.pathname.startsWith(substanceIdentificationPath)
      ) {
        return options.substances.answer(method, url.pathname, body);
      }
      if (options.medicalAnalyses !== undefined && url.pathname.startsWith(medicalAnalysisPath)) {
        return options.medicalAnalyses.answer(method, url.pathname, body);
      }
      const workbench = options.workbenches?.find(({ path }) => url.pathname.startsWith(path));
      if (workbench !== undefined) {
        return workbench.answer(method, url.pathname, body);
      }
      if (options.products !== undefined && url.pathname === characterProductsPath) {
        return options.products.answer(url);
      }
      if (options.encryption?.handles(url.pathname) === true) {
        return options.encryption.answer(method, url.pathname, body);
      }
      if (options.storage !== undefined && url.pathname.startsWith(storagePath)) {
        return options.storage.answer(method, url.pathname, body);
      }

      switch (`${method} ${url.pathname}`) {
        case `GET ${apiRootPath}`:
          return sirenResponse(apiRoot);
        case `GET ${apiVersionPath}`:
          return sirenResponse(options.serverBeforeAbout ? versionRootBeforeAbout : versionRoot);
        case `GET ${devicePath}`:
          return readDevice(options);
        case `GET ${aboutApiPath}`:
          return options.aboutError
            ? errorResponse(options.aboutError.status, options.aboutError.code)
            : sirenResponse(aboutResource(options.serverVersion));
        case `GET ${registrationPath}`:
          return options.registrationError
            ? errorResponse(options.registrationError.status, options.registrationError.code)
            : sirenResponse(registrationResource(device, registrationNetworks));
        case `POST ${registrationPath}`:
          if (options.submitError) {
            device = options.deviceAfterSubmitError ?? device;
            return errorResponse(options.submitError.status, options.submitError.code);
          }
          return sirenResponse(
            registrationResource({ name: 'Lab terminal' }, registrationNetworks),
            201,
          );
        default:
          return openNetwork(method, url.pathname, options, takeOpenFailure, memory);
      }
    }),
  );
  return requests;
}
