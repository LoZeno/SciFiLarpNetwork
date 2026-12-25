import { medicalAnalysisRelation } from '../../src/api/siren';
import type { Interruption } from './fakeContacts';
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

export interface FakeMedicalAnalysesOptions {
  readonly stored?: readonly FakeSample[];
  /** The wait time in force. */
  readonly waitSeconds?: number;
  /** How far the server's clock is ahead of this device's, in milliseconds. */
  readonly clockAheadMs?: number;
}

interface RunningAnalysis {
  readonly id: string;
  readonly requestId: string;
  readonly startedAtUtc: string;
  readonly endsAtMs: number;
  readonly sample: FakeSample | undefined;
  readonly isStopped: boolean;
}

/** The server's medical analyses of one character. */
export class FakeMedicalAnalyses {
  private readonly interruptions = new Map<string, Interruption[]>();
  private current: RunningAnalysis | null = null;
  private count = 0;

  constructor(private readonly options: FakeMedicalAnalysesOptions = {}) {}

  /** Interrupts the next request with this method and route: `GET`, `POST /analyses`, or `GET /analyses/:id`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** Stops the running analysis, as a start on another device does. */
  stop(): void {
    if (this.current !== null && this.secondsLeft(this.current) > 0) {
      this.current = { ...this.current, isStopped: true };
    }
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
        return this.start(body as { readonly requestId: string; readonly sampleCode: string });
      case 'GET /analyses/:id':
        return this.current === null || this.current.id !== id || this.current.isStopped
          ? errorResponse(410, 'errors.analysisStopped')
          : sirenResponse(this.resource(this.current));
      case 'DELETE /analyses/:id':
        if (this.current?.id === id) {
          this.stop();
        }
        return new Response(null, { status: 204 });
      default:
        return errorResponse(404, 'errors.notFound');
    }
  }

  private start({
    requestId,
    sampleCode,
  }: {
    readonly requestId: string;
    readonly sampleCode: string;
  }): Response {
    if (this.current?.requestId === requestId) {
      return this.current.isStopped
        ? errorResponse(410, 'errors.analysisStopped')
        : sirenResponse(this.resource(this.current), 201);
    }
    const code = sampleCode.trim().toUpperCase();
    if (!/^[A-Z0-9]{3,16}$/.test(code)) {
      return errorResponse(400, 'errors.invalidSampleCode');
    }
    const { stored = [sampleFever], waitSeconds = 30, clockAheadMs = 0 } = this.options;
    this.count += 1;
    this.current = {
      id: `analysis-${this.count}`,
      requestId,
      startedAtUtc: new Date(Date.now() + clockAheadMs).toISOString(),
      endsAtMs: performance.now() + waitSeconds * 1000,
      sample: stored.find((sample) => sample.code === code),
      isStopped: false,
    };
    return sirenResponse(this.resource(this.current), 201);
  }

  private secondsLeft({ endsAtMs }: RunningAnalysis): number {
    return Math.max(0, Math.ceil((endsAtMs - performance.now()) / 1000));
  }

  private resource(analysis: RunningAnalysis) {
    const { id, startedAtUtc, sample } = analysis;
    const secondsLeft = this.secondsLeft(analysis);
    const isComplete = secondsLeft === 0;
    const href = `${medicalAnalysisPath}/analyses/${id}`;
    return {
      class: ['medical-analysis'],
      properties: {
        analysisId: id,
        startedAtUtc,
        secondsLeft,
        finding: isComplete ? (sample === undefined ? 'notRecognized' : 'conditions') : null,
        conditions:
          isComplete && sample !== undefined
            ? [{ name: sample.name, description: sample.description }]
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
  ],
};
