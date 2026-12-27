import { medicalAnalysisRelation } from '../../src/api/siren';
import type { Interruption } from './fakeContacts';
import { FakeWaitedRuns, type FakeWaitedRun } from './fakeWaitedRuns';
import { errorResponse, sirenResponse } from './sirenResources';

export const medicalAnalysisPath = '/api/v1/device/medical-analysis';

/** Offered on the session of a character that can analyse samples. */
export const medicalAnalysisFeature = {
  relation: medicalAnalysisRelation,
  title: 'Medical analysis',
  href: medicalAnalysisPath,
};

export interface FakeSample {
  readonly code: string;
  readonly name: string;
  readonly description: string;
}

export const sampleFever: FakeSample = {
  code: 'XK42',
  name: 'Red fever',
  description: 'The skin glows red.\nIt spreads by touch.',
};

/** A character's card, scanned as a blood sample. */
export interface FakePatient {
  readonly qrCode: string;
  readonly conditions: readonly Omit<FakeSample, 'code'>[];
}

export const healthyPatient: FakePatient = {
  qrCode: 'aaaabbbbccccddddeeeeffff00001111',
  conditions: [],
};

export const sickPatient: FakePatient = {
  qrCode: '0123456789abcdef0123456789abcdef',
  conditions: [
    { name: 'Red fever', description: 'The skin glows red.\nIt spreads by touch.' },
    { name: 'Void cough', description: 'A dry cough that gets worse in zero gravity.' },
  ],
};

export interface FakeMedicalAnalysesOptions {
  readonly stored?: readonly FakeSample[];
  readonly patients?: readonly FakePatient[];
  /** The wait time in force. */
  readonly waitSeconds?: number;
  /** How far the server's clock is ahead of this device's, in milliseconds. */
  readonly clockAheadMs?: number;
}

type FakeFinding =
  | { readonly kind: 'notRecognized' | 'healthy' | 'notBloodSample' }
  | { readonly kind: 'conditions'; readonly conditions: FakePatient['conditions'] };

/** The server's medical analyses of one character. */
export class FakeMedicalAnalyses {
  private readonly interruptions = new Map<string, Interruption[]>();
  private readonly runs: FakeWaitedRuns<FakeFinding>;

  constructor(private readonly options: FakeMedicalAnalysesOptions = {}) {
    this.runs = new FakeWaitedRuns('analysis', options.waitSeconds ?? 30, options.clockAheadMs);
  }

  /** Interrupts the next request with this method and route: `GET`, `POST /analyses`, `POST /scanned-analyses`, or
   * `GET /analyses/:id`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** Stops the running analysis, as a start on another device does. */
  stop(): void {
    this.runs.stop();
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const route = path.slice(medicalAnalysisPath.length);
    const id = /^\/analyses\/(.+)$/.exec(route)?.[1];
    const request = `${method} ${id === undefined ? route : '/analyses/:id'}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    if (interruption === 'requestLost') {
      throw new TypeError('Failed to fetch');
    }
    const answer = this.carryOut(request, id, body);
    if (interruption === 'answerLost') {
      throw new TypeError('Failed to fetch');
    }
    return answer;
  }

  private carryOut(request: string, id: string | undefined, body: unknown): Response {
    switch (request) {
      case 'GET':
        return sirenResponse(screenResource);
      case 'POST /analyses':
        return this.startTyped(body as { readonly requestId: string; readonly sampleCode: string });
      case 'POST /scanned-analyses':
        return this.startScanned(
          body as { readonly requestId: string; readonly scannedCode: string },
        );
      case 'GET /analyses/:id': {
        const analysis = this.runs.find(id);
        return analysis === null
          ? errorResponse(410, 'errors.analysisStopped')
          : sirenResponse(this.resource(analysis));
      }
      case 'DELETE /analyses/:id':
        if (this.runs.find(id) !== null) {
          this.stop();
        }
        return new Response(null, { status: 204 });
      default:
        return errorResponse(404, 'errors.notFound');
    }
  }

  private startTyped({
    requestId,
    sampleCode,
  }: {
    readonly requestId: string;
    readonly sampleCode: string;
  }): Response {
    const code = readSampleCode(sampleCode);
    return code === null
      ? errorResponse(400, 'errors.invalidSampleCode')
      : this.start(requestId, this.analyseSampleCode(code));
  }

  private startScanned({
    requestId,
    scannedCode,
  }: {
    readonly requestId: string;
    readonly scannedCode: string;
  }): Response {
    const code = readSampleCode(scannedCode);
    return this.start(
      requestId,
      code === null ? this.analyseBlood(scannedCode) : this.analyseSampleCode(code),
    );
  }

  private analyseSampleCode(code: string): FakeFinding {
    const { stored = [sampleFever] } = this.options;
    const sample = stored.find((known) => known.code === code);
    return sample === undefined
      ? { kind: 'notRecognized' }
      : { kind: 'conditions', conditions: [sample] };
  }

  private analyseBlood(qrCode: string): FakeFinding {
    const { patients = [healthyPatient, sickPatient] } = this.options;
    const patient = patients.find((known) => known.qrCode === qrCode.trim().toLowerCase());
    if (patient === undefined) {
      return { kind: 'notBloodSample' };
    }
    return patient.conditions.length === 0
      ? { kind: 'healthy' }
      : { kind: 'conditions', conditions: patient.conditions };
  }

  private start(requestId: string, found: FakeFinding): Response {
    const analysis = this.runs.start(requestId, found);
    return analysis.isStopped
      ? errorResponse(410, 'errors.analysisStopped')
      : sirenResponse(this.resource(analysis), 201);
  }

  private resource(analysis: FakeWaitedRun<FakeFinding>) {
    const { id, startedAtUtc, result: found } = analysis;
    const secondsLeft = this.runs.secondsLeft(analysis);
    const isComplete = secondsLeft === 0;
    const href = `${medicalAnalysisPath}/analyses/${id}`;
    return {
      class: ['medical-analysis'],
      properties: {
        analysisId: id,
        startedAtUtc,
        secondsLeft,
        finding: isComplete ? found.kind : null,
        conditions:
          isComplete && found.kind === 'conditions'
            ? found.conditions.map(({ name, description }) => ({ name, description }))
            : null,
      },
      links: [
        { rel: ['self'], href },
        { rel: [medicalAnalysisRelation], href: medicalAnalysisPath },
      ],
      actions: isComplete
        ? []
        : [
            {
              name: 'stop-analysis',
              title: 'Stop analysis',
              href,
              method: 'DELETE',
              type: 'application/json',
            },
          ],
    };
  }
}

/** @returns the stored form of a sample code, or `null` for any other text. */
function readSampleCode(text: string): string | null {
  const code = text.trim().toUpperCase();
  return /^[A-Z0-9]{3,16}$/.test(code) ? code : null;
}

const screenResource = {
  class: ['medical-analysis-screen'],
  properties: { maximumCodeLength: 16 },
  links: [{ rel: ['self'], href: medicalAnalysisPath }],
  actions: [
    {
      name: 'start-analysis',
      title: 'Analyse',
      href: `${medicalAnalysisPath}/analyses`,
      method: 'POST',
      type: 'application/json',
      fields: [
        { name: 'requestId', type: 'text' },
        { name: 'sampleCode', type: 'text' },
      ],
    },
    {
      name: 'start-scanned-analysis',
      title: 'Scan sample',
      href: `${medicalAnalysisPath}/scanned-analyses`,
      method: 'POST',
      type: 'application/json',
      fields: [
        { name: 'requestId', type: 'text' },
        { name: 'scannedCode', type: 'text' },
      ],
    },
  ],
};
