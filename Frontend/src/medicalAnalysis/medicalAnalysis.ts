import type { ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';
import type { CodeSource } from '../scanning/CodeEntry';
import type { CodeStart, WaitedRun } from '../waiting/useWaitedResult';

export interface MedicalAnalysisScreen {
  /** The action that starts an analysis of a code entered in this way. */
  readonly start: Readonly<Record<CodeSource, SirenAction>>;
  readonly maximumCodeLength: number | undefined;
}

export interface AnalysedCondition {
  readonly name: string;
  readonly description: string;
}

/** What an analysis found once its wait is over. */
export type AnalysisFinding =
  | { readonly kind: 'conditions'; readonly conditions: readonly AnalysedCondition[] }
  | { readonly kind: 'notRecognized' | 'healthy' | 'notBloodSample' };

export interface MedicalAnalysis extends WaitedRun {
  /** `null` while the analysis runs. */
  readonly finding: AnalysisFinding | null;
}

const codeFields = { type: 'sampleCode', scan: 'scannedCode' } as const;

export async function loadMedicalAnalysisScreen(
  client: ApiClient,
  href: string,
): Promise<MedicalAnalysisScreen> {
  const entity = await client.getResource(href);
  const type = findAction(entity, 'start-analysis');
  const scan = findAction(entity, 'start-scanned-analysis');
  if (type === null || scan === null) {
    throw unreadable();
  }
  const maximumCodeLength = entity.properties?.maximumCodeLength;
  return {
    start: { type, scan },
    maximumCodeLength: typeof maximumCodeLength === 'number' ? maximumCodeLength : undefined,
  };
}

export async function startAnalysis(
  client: ApiClient,
  screen: MedicalAnalysisScreen,
  { requestId, source, code }: CodeStart,
): Promise<SirenEntity> {
  const entity = await client.submitAction(
    screen.start[source],
    { requestId, [codeFields[source]]: code },
    { mayGiveUp: true },
  );
  if (entity === null) {
    throw unreadable();
  }
  return entity;
}

export function readAnalysis(entity: SirenEntity): MedicalAnalysis {
  const href = linkHref(entity, 'self');
  const secondsLeft = entity.properties?.secondsLeft;
  if (href === null || typeof secondsLeft !== 'number') {
    throw unreadable();
  }
  const finding = readFinding(entity.properties ?? {});
  const stop = findAction(entity, 'stop-analysis');
  if (finding === null && stop === null) {
    throw unreadable();
  }
  return { href, secondsLeft, finding, stop };
}

function readFinding({
  finding,
  conditions,
}: Readonly<Record<string, unknown>>): AnalysisFinding | null {
  if (finding === null || finding === undefined) {
    return null;
  }
  if (finding === 'notRecognized' || finding === 'healthy' || finding === 'notBloodSample') {
    return { kind: finding };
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
