import type { ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

export interface MedicalAnalysisScreen {
  readonly start: SirenAction;
  readonly maximumCodeLength: number | undefined;
}

export interface AnalysedCondition {
  readonly name: string;
  readonly description: string;
}

/** What an analysis found once its wait is over. */
export type AnalysisFinding =
  | { readonly kind: 'conditions'; readonly conditions: readonly AnalysedCondition[] }
  | { readonly kind: 'notRecognized' };

export interface MedicalAnalysis {
  readonly href: string;
  /** How long the server still waits, by its own clock. */
  readonly secondsLeft: number;
  /** `null` while the analysis runs. */
  readonly finding: AnalysisFinding | null;
  /** The action that stops it; `null` once it is complete. */
  readonly stop: SirenAction | null;
}

/** One start of an analysis; a retry after a lost answer carries the same request id. */
export interface AnalysisStart {
  readonly requestId: string;
  readonly sampleCode: string;
}

export async function loadMedicalAnalysisScreen(
  client: ApiClient,
  href: string,
): Promise<MedicalAnalysisScreen> {
  const entity = await client.getResource(href);
  const start = findAction(entity, 'start-analysis');
  if (start === null) {
    throw unreadable();
  }
  const maximumCodeLength = entity.properties?.maximumCodeLength;
  return {
    start,
    maximumCodeLength: typeof maximumCodeLength === 'number' ? maximumCodeLength : undefined,
  };
}

export async function startAnalysis(
  client: ApiClient,
  action: SirenAction,
  { requestId, sampleCode }: AnalysisStart,
): Promise<MedicalAnalysis> {
  const entity = await client.submitAction(action, { requestId, sampleCode }, { mayGiveUp: true });
  if (entity === null) {
    throw unreadable();
  }
  return readAnalysis(entity);
}

/** Asks for the result; before the wait is over the answer says how long is left. */
export async function askForResult(client: ApiClient, href: string): Promise<MedicalAnalysis> {
  return readAnalysis(await client.getResource(href));
}

/** Stops a running analysis. One that cannot be stopped only runs to its end unseen, so a failure is not reported. */
export function stopAnalysis(client: ApiClient, { stop }: MedicalAnalysis): void {
  if (stop !== null) {
    client.submitAction(stop, {}, { mayGiveUp: true }).catch(() => undefined);
  }
}

function readAnalysis(entity: SirenEntity): MedicalAnalysis {
  const href = linkHref(entity, 'self');
  const secondsLeft = entity.properties?.secondsLeft;
  if (href === null || typeof secondsLeft !== 'number') {
    throw unreadable();
  }
  return {
    href,
    secondsLeft,
    finding: readFinding(entity.properties ?? {}),
    stop: findAction(entity, 'stop-analysis'),
  };
}

function readFinding({
  finding,
  conditions,
}: Readonly<Record<string, unknown>>): AnalysisFinding | null {
  if (finding === null || finding === undefined) {
    return null;
  }
  if (finding === 'notRecognized') {
    return { kind: 'notRecognized' };
  }
  if (finding === 'conditions' && Array.isArray(conditions)) {
    return { kind: 'conditions', conditions: conditions.map(readCondition) };
  }
  throw unreadable();
}

function readCondition(value: unknown): AnalysedCondition {
  const { name, description } = (value ?? {}) as Readonly<Record<string, unknown>>;
  if (typeof name !== 'string') {
    throw unreadable();
  }
  return { name, description: typeof description === 'string' ? description : '' };
}
