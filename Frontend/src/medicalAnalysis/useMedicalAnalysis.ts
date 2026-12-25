import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { isRefusal, newRequestId } from '../api/clientRequests';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import type { CodeSource } from '../scanning/CodeEntry';
import {
  askForResult,
  startAnalysis,
  stopAnalysis,
  type AnalysisStart,
  type MedicalAnalysis,
  type MedicalAnalysisScreen,
} from './medicalAnalysis';

/** Why the result could not be read; a refusal is final, after anything else the player may ask again. */
export interface ResultFailure {
  readonly code: string;
  readonly isFinal: boolean;
}

/** The analysis on screen. */
export interface ShownAnalysis {
  readonly analysis: MedicalAnalysis;
  readonly failure: ResultFailure | null;
  /** The player asked again after a failure, so the seconds left are not waited for once more. */
  readonly asksNow: boolean;
}

/**
 * Runs one analysis at a time. The result is asked for after the seconds the server says are left, never by comparing
 * this device's clock with the server's. Leaving the screen stops the running analysis.
 */
export function useMedicalAnalysis(client: ApiClient, isLostAccess: (code: string) => boolean) {
  const [shown, setShown] = useState<ShownAnalysis | null>(null);
  const unanswered = useRef<AnalysisStart | null>(null);
  const hasLeft = useRef(false);
  const latest = useRef({ client, isLostAccess, shown });
  latest.current = { client, isLostAccess, shown };

  useEffect(() => {
    hasLeft.current = false;
    return () => {
      hasLeft.current = true;
      if (latest.current.shown !== null) {
        stopAnalysis(latest.current.client, latest.current.shown.analysis);
      }
    };
  }, []);

  useEffect(() => {
    if (shown === null || shown.failure !== null || shown.analysis.finding !== null) {
      return undefined;
    }
    const { analysis, asksNow } = shown;
    let active = true;
    const ask = async () => {
      try {
        const answer = await askForResult(latest.current.client, analysis.href);
        if (active) {
          setShown(running(answer));
        }
      } catch (error: unknown) {
        const code = errorCodeOf(error);
        if (active && !latest.current.isLostAccess(code)) {
          setShown({ analysis, failure: { code, isFinal: isRefusal(error) }, asksNow: false });
        }
      }
    };
    const timer = setTimeout(
      () => void ask(),
      asksNow ? 0 : Math.max(1, analysis.secondsLeft) * 1000,
    );
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [shown]);

  return {
    shown,
    /** Starts an analysis; the same code after a lost answer repeats the same start. */
    async start(
      screen: MedicalAnalysisScreen,
      code: string,
      source: CodeSource,
    ): Promise<MedicalAnalysis> {
      const request =
        unanswered.current?.code === code && unanswered.current.source === source
          ? unanswered.current
          : { requestId: newRequestId(), source, code };
      unanswered.current = request;
      try {
        const analysis = await startAnalysis(client, screen, request);
        unanswered.current = null;
        if (hasLeft.current) {
          stopAnalysis(client, analysis);
        }
        return analysis;
      } catch (error: unknown) {
        if (isRefusal(error)) {
          unanswered.current = null;
        }
        throw error;
      }
    },
    show(analysis: MedicalAnalysis): void {
      setShown(running(analysis));
    },
    askAgain(): void {
      setShown((current) =>
        current === null ? null : { ...current, failure: null, asksNow: true },
      );
    },
    /** Puts the analysis away, and stops it when it still runs. */
    close(): void {
      if (shown !== null) {
        stopAnalysis(client, shown.analysis);
      }
      setShown(null);
    },
  };
}

function running(analysis: MedicalAnalysis): ShownAnalysis {
  return { analysis, failure: null, asksNow: false };
}
