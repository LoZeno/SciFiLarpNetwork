import { http, HttpResponse, type HttpHandler } from 'msw/http';
import { delay } from 'msw/utils/delay';
import {
  failure,
  isFailure,
  pending,
  type FakeAnswer,
  type FakeApiScenario,
  type FakeCardsScenario,
  type FakeNetwork,
  type FakeWorkbenchScenario,
} from './FakeApiScenario';
import { noteAnswer, prepareArrivals } from './fakeArrivals';
import { breachAlertsPath, FakeBreachAlerts } from './fakeBreachAlerts';
import { FakeBreaches, remoteBreachPath, remoteNetworksPath } from './fakeBreaches';
import { characterProductsPath, FakeCharacterProducts } from './fakeCharacterProducts';
import {
  biochemistryLabFeature,
  FakeWorkbench,
  medicalChemistryLabFeature,
  technicalWorkbenchFeature,
  type WorkbenchFeature,
} from './fakeWorkbench';
import { contactsPath, FakeContacts } from './fakeContacts';
import {
  computerDatapadsPath,
  datapadsPath,
  datapadsToEncryptPath,
  FakeDatapads,
} from './fakeDatapads';
import type { FakeCard, FakeCardIdentification } from './fakeCardIdentification';
import { computerPath, encryptionRequestsPath, FakeEncryption } from './fakeEncryption';
import { FakeHackingChallenges, hackingChallengesPath } from './fakeHackingChallenges';
import { fakeItems, itemIdentificationPath, itemImagesPath } from './fakeItems';
import { fakeSubstances, substanceIdentificationPath, substanceImagesPath } from './fakeSubstances';
import { FakeMailbox, mailboxPath } from './fakeMailbox';
import { FakeMedicalAnalyses, medicalAnalysisPath } from './fakeMedicalAnalyses';
import { FakeNews, newsPath } from './fakeNews';
import { notePendingAccess, preparePendingAccess } from './fakePendingAccess';
import { FakeStorage, storagePath } from './fakeStorage';
import {
  aboutApiPath,
  aboutResource,
  apiRoot,
  apiRootPath,
  apiVersionPath,
  breachPath,
  characterSessionResource,
  devicePath,
  deviceResource,
  errorResponse,
  hackingSessionPath,
  networkHref,
  networkResource,
  networksPath,
  registrationPath,
  registrationResource,
  requestLocale,
  sampleServerVersion,
  sessionPath,
  signInCredentialsResource,
  sirenResponse,
  versionRoot,
  versionRootBeforeAbout,
  type SirenNetwork,
} from './sirenResources';

/** Answers `answer`: never for `pending`, with the refusal for a failure, otherwise with `succeed(answer)`. */
async function respond<TSuccess>(
  answer: FakeAnswer<TSuccess>,
  succeed: (success: TSuccess) => Response,
): Promise<Response> {
  if (answer === pending) {
    await delay('infinite');
  }
  return isFailure(answer)
    ? errorResponse(answer.status, answer.code)
    : succeed(answer as TSuccess);
}

/** The About resource's answer; a server built before the About page has none. */
function aboutAnswer(
  about: FakeApiScenario['about'],
): FakeAnswer<{ readonly serverVersion: string }> {
  if (about === 'beforeAbout') {
    return failure(404, 'errors.notFound');
  }
  return about ?? { serverVersion: sampleServerVersion };
}

/** A small coloured picture standing in for a network's uploaded background image. */
const backgroundImage = `<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="900" viewBox="0 0 1600 900">
<defs><linearGradient id="sky" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#1b0f3a"/><stop offset="1" stop-color="#d9772b"/></linearGradient></defs>
<rect width="1600" height="900" fill="url(#sky)"/><circle cx="1180" cy="560" r="210" fill="#f6c453" opacity="0.8"/></svg>`;

function sirenNetwork(network: FakeNetwork, theme: string): SirenNetwork {
  return {
    networkId: network.code,
    code: network.code,
    name: network.name,
    theme: network.theme ?? theme,
    ...(network.backgroundImage === true
      ? { backgroundImageHref: `${networkHref(network.code)}/background-image` }
      : {}),
  };
}

function fakeContacts({ contacts = {} }: FakeApiScenario): FakeContacts {
  const fake = new FakeContacts(contacts.stored);
  for (const [request, interruption] of Object.entries(contacts.interruptions ?? {})) {
    fake.interrupt(request, interruption);
  }
  return fake;
}

function fakeEncryption({ encryption = {} }: FakeApiScenario): FakeEncryption {
  const fake = new FakeEncryption(encryption);
  for (const [request, interruption] of Object.entries(encryption.interruptions ?? {})) {
    fake.interrupt(request, interruption);
  }
  return fake;
}

function fakeStorage({ storage = {} }: FakeApiScenario, encryption: FakeEncryption): FakeStorage {
  const fake = new FakeStorage(storage.stored, encryption, storage.protectionLevel);
  for (const [request, interruption] of Object.entries(storage.interruptions ?? {})) {
    fake.interrupt(request, interruption);
  }
  return fake;
}

/** A picture for every media item a story shows. */
const fakePicture =
  '<svg xmlns="http://www.w3.org/2000/svg" width="320" height="180"><rect width="320" height="180" fill="#123"/>' +
  '<path d="M20 150 L120 60 L200 130 L250 90 L300 150 Z" fill="#4ad"/></svg>';

/** The networks most stories use: none keeps a theme, so they all follow the toolbar. */
export const sampleNetworks: readonly FakeNetwork[] = [
  { code: 'public', name: 'Public Net' },
  { code: 'alpha', name: 'Alpha Group' },
  { code: 'medbay', name: 'Medical Bay' },
];

/**
 * Builds the Siren API of `scenario`.
 * @param theme Returns the theme chosen in the toolbar when a request arrives, so switching it needs no new handlers.
 */
export function fakeApiHandlers(scenario: FakeApiScenario, theme: () => string): HttpHandler[] {
  const device = scenario.device ?? sampleNetworks;
  const deviceNetworks = Array.isArray(device) ? (device as readonly FakeNetwork[]) : [];
  const sirenNetworks = () => deviceNetworks.map((network) => sirenNetwork(network, theme()));
  const findNetwork = (code: unknown) =>
    deviceNetworks.find((network) => network.code === code) ?? null;
  const contacts = fakeContacts(scenario);
  const answerContacts = async (request: Request): Promise<Response> => {
    if (scenario.contacts?.pending === true) {
      await delay('infinite');
    }
    const path = new URL(request.url).pathname;
    const body = request.method === 'GET' ? null : await request.json();
    try {
      const answer = contacts.answer(request.method, path, body);
      if (
        scenario.contacts?.changedOnceOpened === true &&
        request.method === 'GET' &&
        path !== contactsPath
      ) {
        contacts.changeElsewhere((stored) =>
          stored.map((contact) => ({ ...contact, version: contact.version + 1 })),
        );
      }
      return answer;
    } catch {
      return HttpResponse.error();
    }
  };
  const encryption = fakeEncryption(scenario);
  const answerEncryption = async (request: Request): Promise<Response> => {
    const body = request.method === 'GET' ? null : await request.json();
    try {
      return encryption.answer(request.method, new URL(request.url).pathname, body);
    } catch {
      return HttpResponse.error();
    }
  };
  const storage = fakeStorage(scenario, encryption);
  const answerStorage = async (request: Request): Promise<Response> => {
    const path = new URL(request.url).pathname;
    const body = request.method === 'GET' ? null : await request.json();
    try {
      const answer = storage.answer(request.method, path, body);
      if (
        scenario.storage?.changedOnceOpened === true &&
        request.method === 'GET' &&
        path !== storagePath
      ) {
        storage.changeElsewhere((stored) =>
          stored.map((item) => ({ ...item, version: item.version + 100 })),
        );
      }
      return answer;
    } catch {
      return HttpResponse.error();
    }
  };
  const datapads = new FakeDatapads(scenario.datapads?.stored, storage, scenario.encryption);
  scenario.datapads?.hacked?.forEach((targetId) => datapads.hack(targetId));
  for (const [request, interruption] of Object.entries(scenario.datapads?.interruptions ?? {})) {
    datapads.interrupt(request, interruption);
  }
  const answerDatapads = async (request: Request): Promise<Response> => {
    const body = request.method === 'GET' ? null : await request.json();
    try {
      return datapads.answer(request.method, new URL(request.url).pathname, body);
    } catch {
      return HttpResponse.error();
    }
  };
  const mailbox = new FakeMailbox(scenario.mailbox?.messages, {
    contacts,
    storage,
    encryption,
    protectionLevel: scenario.mailbox?.protectionLevel ?? 0,
  });
  for (const [request, interruption] of Object.entries(scenario.mailbox?.interruptions ?? {})) {
    mailbox.interrupt(request, interruption);
  }
  const answerMailbox = async (request: Request): Promise<Response> => {
    if (scenario.mailbox?.pending === true) {
      await delay('infinite');
    }
    noteAnswer(new URL(request.url).pathname);
    if (scenario.mailbox?.failure !== undefined) {
      return errorResponse(scenario.mailbox.failure.status, scenario.mailbox.failure.code);
    }
    const body = request.method === 'GET' ? null : await request.json();
    try {
      return mailbox.answer(request.method, new URL(request.url), body);
    } catch {
      return HttpResponse.error();
    }
  };
  const news = new FakeNews(scenario.news?.stories, undefined, scenario.news?.cybersecurityLevel);
  for (const [request, interruption] of Object.entries(scenario.news?.interruptions ?? {})) {
    news.interrupt(request, interruption);
  }
  const answerNews = async (request: Request): Promise<Response> => {
    if (scenario.news?.pending === true) {
      await delay('infinite');
    }
    noteAnswer(new URL(request.url).pathname);
    if (scenario.news?.failure !== undefined) {
      return errorResponse(scenario.news.failure.status, scenario.news.failure.code);
    }
    const body = request.method === 'GET' ? null : await request.json();
    try {
      const path = new URL(request.url).pathname;
      const answer = news.answer(request.method, path, body);
      if (scenario.news?.endsOnceRead === true && request.method === 'POST') {
        news.end(path.split('/').at(-2) ?? '');
      }
      return answer;
    } catch {
      return HttpResponse.error();
    }
  };
  const medicalAnalyses = new FakeMedicalAnalyses(scenario.medicalAnalyses);
  for (const [request, interruption] of Object.entries(
    scenario.medicalAnalyses?.interruptions ?? {},
  )) {
    medicalAnalyses.interrupt(request, interruption);
  }
  const answerMedicalAnalyses = async (request: Request): Promise<Response> => {
    const body = request.method === 'GET' ? null : await request.json();
    try {
      return medicalAnalyses.answer(request.method, new URL(request.url).pathname, body);
    } catch {
      return HttpResponse.error();
    }
  };
  const products = new FakeCharacterProducts(scenario.products?.stored);
  if (scenario.products?.interruption !== undefined) {
    products.interrupt(scenario.products.interruption);
  }
  const answerProducts = (request: Request): Response => {
    try {
      return products.answer(new URL(request.url));
    } catch {
      return HttpResponse.error();
    }
  };
  const hackingChallenges = new FakeHackingChallenges(scenario.hackingChallenges);
  const breaches = new FakeBreaches(scenario.breaches);
  for (const [request, interruption] of Object.entries(scenario.breaches?.interruptions ?? {})) {
    breaches.interrupt(request, interruption);
  }
  const breachAlerts = new FakeBreachAlerts(scenario.breachAlerts?.stored);
  for (const [request, interruption] of Object.entries(
    scenario.breachAlerts?.interruptions ?? {},
  )) {
    breachAlerts.interrupt(request, interruption);
  }
  const answerBreachAlerts = async (request: Request): Promise<Response> => {
    const body = request.method === 'GET' ? null : await request.json();
    try {
      return breachAlerts.answer(request.method, new URL(request.url).pathname, body);
    } catch {
      return HttpResponse.error();
    }
  };
  hackingChallenges.whenOpened((targetId) => {
    datapads.hack(targetId);
    breaches.breach(targetId);
    breachAlerts.track(targetId);
  });
  hackingChallenges.whenFailed((targetId, seconds) => {
    breaches.coolDown(targetId, seconds);
    breachAlerts.coolDown(targetId, seconds);
  });
  for (const [request, interruption] of Object.entries(
    scenario.hackingChallenges?.interruptions ?? {},
  )) {
    hackingChallenges.interrupt(request, interruption);
  }
  const answerHackingChallenges = async (request: Request): Promise<Response> => {
    const path = new URL(request.url).pathname;
    if (scenario.hackingChallenges?.keysPending === true && path.endsWith('/keys')) {
      await delay('infinite');
    }
    const body = request.method === 'GET' ? null : await request.json();
    try {
      return hackingChallenges.answer(request.method, path, body);
    } catch {
      return HttpResponse.error();
    }
  };
  const answerBreaches = async (request: Request): Promise<Response> => {
    const url = new URL(request.url);
    if (scenario.breaches?.accessPending === true && url.pathname.endsWith('/hacking-access')) {
      notePendingAccess();
      await delay('infinite');
    }
    const body = request.method === 'POST' ? await request.json() : null;
    try {
      return breaches.answer(request.method, url, body);
    } catch {
      return HttpResponse.error();
    }
  };
  preparePendingAccess();
  prepareArrivals(() => {
    scenario.arrivals?.alerts?.forEach((alert) => breachAlerts.raise(alert));
    scenario.arrivals?.messages?.forEach((message) => mailbox.deliver(message));
    scenario.arrivals?.stories?.forEach((story) => news.publish(story));
  });
  let registration = scenario.registration ?? 'new';

  return [
    http.get(`*${apiRootPath}`, () => sirenResponse(apiRoot)),
    http.get(`*${apiVersionPath}`, () =>
      sirenResponse(scenario.about === 'beforeAbout' ? versionRootBeforeAbout : versionRoot),
    ),
    http.get(`*${devicePath}`, () =>
      respond(device, (networks) =>
        networks === 'notRegistered'
          ? errorResponse(403, 'errors.deviceNotRegistered')
          : sirenResponse(deviceResource(sirenNetworks())),
      ),
    ),
    http.get(`*${registrationPath}`, () =>
      respond(registration, (answer) =>
        sirenResponse(
          registrationResource(
            answer === 'new' ? null : { name: answer.deviceName },
            sirenNetworks(),
          ),
        ),
      ),
    ),
    http.post(`*${registrationPath}`, async () => {
      const answer = scenario.register ?? 'registered';
      if (isFailure(answer) && scenario.registeredMeanwhile !== undefined) {
        registration = { deviceName: scenario.registeredMeanwhile };
      }
      return respond(answer, () =>
        sirenResponse(registrationResource({ name: 'Lab terminal' }, sirenNetworks()), 201),
      );
    }),
    http.get(`*${networksPath}/:code/background-image`, () =>
      HttpResponse.text(backgroundImage, { headers: { 'Content-Type': 'image/svg+xml' } }),
    ),
    http.get(`*${networksPath}/:code`, ({ params }) => {
      const network = findNetwork(params.code);
      return network === null
        ? errorResponse(403, 'errors.deviceNetworkNotAllowed')
        : respond(scenario.openNetwork ?? 'open', () =>
            sirenResponse(networkResource({ networkId: network.code, name: network.name })),
          );
    }),
    http.post(`*${networksPath}/:code/sign-in`, ({ params }) =>
      respond(scenario.signIn ?? 'signedIn', () =>
        sirenResponse(
          characterSessionResource({ title: null, name: 'Kira', networkCode: String(params.code) }),
          201,
        ),
      ),
    ),
    http.post(`*${networksPath}/:code/credentials`, () =>
      respond(scenario.createCredentials ?? 'signedIn', (answer) =>
        sirenResponse(
          signInCredentialsResource(answer === 'signedIn' ? null : answer.savedOnly),
          201,
        ),
      ),
    ),
    http.get(`*${sessionPath}`, () =>
      respond(scenario.session ?? { title: 'Captain', name: 'Kira' }, (character) =>
        sirenResponse(
          characterSessionResource({
            ...character,
            networkCode: deviceNetworks[0]?.code ?? '',
          }),
        ),
      ),
    ),
    http.delete(`*${sessionPath}`, () =>
      respond(scenario.endSession ?? 'ended', () => {
        breaches.end();
        return new HttpResponse(null, { status: 204 });
      }),
    ),
    http.post(`*${networksPath}/:code/hacking-access`, ({ request }) => answerBreaches(request)),
    http.all(`*${hackingSessionPath}`, ({ request }) => answerBreaches(request)),
    http.all(`*${remoteNetworksPath}`, ({ request }) => answerBreaches(request)),
    http.all(`*${remoteBreachPath}`, ({ request }) => answerBreaches(request)),
    http.all(`*${breachPath}`, ({ request }) => answerBreaches(request)),
    http.all(`*${breachPath}/*`, ({ request }) => answerBreaches(request)),
    http.all(`*${breachAlertsPath}`, ({ request }) => answerBreachAlerts(request)),
    http.all(`*${breachAlertsPath}/*`, ({ request }) => answerBreachAlerts(request)),
    http.all(`*${contactsPath}`, ({ request }) => answerContacts(request)),
    http.all(`*${contactsPath}/*`, ({ request }) => answerContacts(request)),
    http.all(`*${mailboxPath}`, ({ request }) => answerMailbox(request)),
    http.all(`*${mailboxPath}/*`, ({ request }) => answerMailbox(request)),
    http.all(`*${newsPath}`, ({ request }) => answerNews(request)),
    http.all(`*${newsPath}/*`, ({ request }) => answerNews(request)),
    http.all(`*${storagePath}`, ({ request }) => answerStorage(request)),
    http.all(`*${storagePath}/*`, ({ request }) => answerStorage(request)),
    http.all(`*${computerDatapadsPath}`, ({ request }) => answerDatapads(request)),
    http.all(`*${datapadsToEncryptPath}`, ({ request }) => answerDatapads(request)),
    http.all(`*${datapadsToEncryptPath}/*`, ({ request }) => answerDatapads(request)),
    http.all(`*${computerDatapadsPath}/*`, ({ request }) => answerDatapads(request)),
    http.all(`*${computerPath}`, ({ request }) => answerEncryption(request)),
    http.all(`*${computerPath}/*`, ({ request }) => answerEncryption(request)),
    http.all(`*${encryptionRequestsPath}/*`, ({ request }) => answerEncryption(request)),
    http.all(`*${datapadsPath}`, ({ request }) => answerDatapads(request)),
    http.all(`*${datapadsPath}/*`, ({ request }) => answerDatapads(request)),
    http.all(`*${hackingChallengesPath}`, ({ request }) => answerHackingChallenges(request)),
    http.all(`*${hackingChallengesPath}/*`, ({ request }) => answerHackingChallenges(request)),
    ...cardIdentificationHandlers(
      fakeItems(scenario.items),
      scenario.items,
      itemIdentificationPath,
      itemImagesPath,
    ),
    ...cardIdentificationHandlers(
      fakeSubstances(scenario.substances, scenario.substances?.readableRoles),
      scenario.substances,
      substanceIdentificationPath,
      substanceImagesPath,
    ),
    http.all(`*${medicalAnalysisPath}`, ({ request }) => answerMedicalAnalyses(request)),
    http.all(`*${medicalAnalysisPath}/*`, ({ request }) => answerMedicalAnalyses(request)),
    ...workbenchHandlers(scenario.medicalChemistryLab, medicalChemistryLabFeature),
    ...workbenchHandlers(scenario.biochemistryLab, biochemistryLabFeature),
    ...workbenchHandlers(scenario.technicalWorkbench, technicalWorkbenchFeature),
    http.get(`*${characterProductsPath}`, ({ request }) => answerProducts(request)),
    http.get(
      '*/api/v1/device/media/:mediaId/content',
      () => new HttpResponse(fakePicture, { headers: { 'Content-Type': 'image/svg+xml' } }),
    ),
    http.get(`*${aboutApiPath}`, ({ request }) =>
      respond(aboutAnswer(scenario.about), ({ serverVersion }) =>
        sirenResponse(
          aboutResource(serverVersion, requestLocale(request.headers.get('Accept-Language'))),
        ),
      ),
    ),
  ];
}

/** The requests of one identification screen and of its pictures. */
function cardIdentificationHandlers<Card extends FakeCard>(
  cards: FakeCardIdentification<Card>,
  scenario: FakeCardsScenario<Card> | undefined,
  path: string,
  imagesPath: string,
): HttpHandler[] {
  for (const [request, interruption] of Object.entries(scenario?.interruptions ?? {})) {
    cards.interrupt(request, interruption);
  }
  const answer = async (request: Request): Promise<Response> => {
    const body = request.method === 'GET' ? null : await request.json();
    try {
      return cards.answer(request.method, new URL(request.url).pathname, body);
    } catch {
      return HttpResponse.error();
    }
  };
  return [
    http.all(`*${path}`, ({ request }) => answer(request)),
    http.all(`*${path}/*`, ({ request }) => answer(request)),
    http.get(`*${imagesPath}/:imageId`, () =>
      scenario?.picturesMissing === true
        ? errorResponse(404, 'errors.notFound')
        : new HttpResponse(fakePicture, { headers: { 'Content-Type': 'image/svg+xml' } }),
    ),
  ];
}

/** The requests of one workbench. */
function workbenchHandlers(
  scenario: FakeWorkbenchScenario | undefined,
  feature: WorkbenchFeature,
): HttpHandler[] {
  const workbench = new FakeWorkbench(scenario, feature);
  for (const [request, interruption] of Object.entries(scenario?.interruptions ?? {})) {
    workbench.interrupt(request, interruption);
  }
  const answer = async (request: Request): Promise<Response> => {
    const body = request.method === 'GET' ? null : await request.json();
    try {
      return workbench.answer(request.method, new URL(request.url).pathname, body);
    } catch {
      return HttpResponse.error();
    }
  };
  return [
    http.all(`*${workbench.path}`, ({ request }) => answer(request)),
    http.all(`*${workbench.path}/*`, ({ request }) => answer(request)),
  ];
}
