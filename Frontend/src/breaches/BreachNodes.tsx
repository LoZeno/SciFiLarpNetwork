import { useEffect, useRef, useState } from 'react';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionMark } from '../encryption/EncryptionMark';
import { ChallengeCooldown } from '../hacking/ChallengeCooldown';
import type { HackedTarget } from '../hacking/HackingChallengeLayer';
import type { ChallengeTarget } from '../hacking/hackingChallenge';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { LoadingLine } from '../hud/Crt';
import { HudField } from '../hud/HudField';
import { ListPaging } from '../hud/ListPaging';
import { LockMark } from '../hud/LockMark';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { useIsLeaving } from '../signedIn/PageStage';
import type { BreachedPlaceProps } from './BreachedNetworkPage';
import {
  isBreachNodeKind,
  loadNodePage,
  nodeSearch,
  openNode,
  type BreachNode,
  type BreachNodePage,
  type GoToNodePlace,
  type NodePlace,
} from './breachNode';
import type { NodeHacking } from './NodeChallenge';

/** How long the hacker stops typing before the search is sent. */
const searchDelayMs = 300;

/**
 * The page of the list at `place`, read again whenever `readings` changes. The last one read stays in view meanwhile, and
 * after a failed read, as one may fail on a weak network.
 */
function useNodePage(
  href: string,
  { search, pageNumber }: NodePlace,
  readings: number,
  isLostAccess: (code: string) => boolean,
) {
  const client = useDeviceApiClient();
  const key = `${readings} ${pageNumber} ${search}`;
  const attempt = useRef({ key, count: 0 });
  if (attempt.current.key !== key) {
    attempt.current = { key, count: attempt.current.count + 1 };
  }
  const load = useLoad(
    () => loadNodePage(client, href, { search, pageNumber }),
    attempt.current.count,
  );
  const last = useRef<{
    readonly page: BreachNodePage;
    readonly search: string;
    readonly reading: number;
  } | null>(null);
  if (load.state === 'loaded') {
    last.current = { page: load.value, search, reading: attempt.current.count };
  }
  const failure = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;
  useEffect(() => {
    if (failure !== null) {
      isLostAccessRef.current(failure);
    }
  }, [failure]);
  return {
    shown: last.current?.page ?? null,
    shownSearch: last.current?.search ?? '',
    reading: last.current?.reading ?? 0,
    failure,
    answeredPage: load.state === 'loaded' ? load.value.pageNumber : null,
  };
}

/**
 * The search as typed, which goes into the page's address once the hacker stops typing, and follows Back and Forward.
 * It is not sent while the list `isPaused`.
 */
function useTypedSearch(place: NodePlace, onPlace: GoToNodePlace, isPaused: boolean) {
  const [text, setText] = useState(place.search);
  const sent = useRef(place.search);
  const latest = useRef({ place, onPlace });
  latest.current = { place, onPlace };
  const search = text.trim();

  useEffect(() => {
    if (isPaused || search === sent.current) {
      return undefined;
    }
    const timer = window.setTimeout(() => {
      sent.current = search;
      const { place: current, onPlace: go } = latest.current;
      go({ ...current, search, pageNumber: 1 }, { replace: true });
    }, searchDelayMs);
    return () => window.clearTimeout(timer);
  }, [search, isPaused]);

  useEffect(() => {
    if (place.search !== sent.current) {
      sent.current = place.search;
      setText(place.search);
    }
  }, [place.search]);

  return { text, setText };
}

/** The inboxes and Storages a hacker can reach in the breached network (WEBFORM-16). */
export function BreachNodes({
  href,
  place,
  onPlace,
  hacking,
  challengesHref,
  isLostAccess,
}: BreachedPlaceProps & {
  readonly href: string;
  readonly place: NodePlace;
  readonly onPlace: GoToNodePlace;
  readonly hacking: NodeHacking;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [refreshes, setRefreshes] = useState(0);
  const [isOpening, setIsOpening] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  // A list that leaves, or that is behind a game, must not take the hacker anywhere.
  const isPaused = useIsLeaving() || !hacking.isIdle;
  const { text, setText } = useTypedSearch(place, onPlace, isPaused);
  const { shown, shownSearch, reading, failure, answeredPage } = useNodePage(
    href,
    place,
    refreshes + hacking.changes,
    isLostAccess,
  );
  const latest = useRef({ place, onPlace, isShown: true });
  latest.current.place = place;
  latest.current.onPlace = onPlace;

  useEffect(() => {
    const page = latest.current;
    page.isShown = true;
    return () => {
      page.isShown = false;
    };
  }, []);

  useEffect(() => {
    // A page past the end, as one becomes when nodes go away, is answered with the last page there is.
    const { place: current, onPlace: go } = latest.current;
    if (!isPaused && answeredPage !== null && answeredPage !== current.pageNumber) {
      go({ ...current, pageNumber: answeredPage }, { replace: true });
    }
  }, [answeredPage, isPaused]);

  function refresh() {
    setRefreshes((count) => count + 1);
  }

  /** After the page was loaded again the node of a running challenge may be on another page: then only its kind shows. */
  function knownTarget({ kind, id }: ChallengeTarget): HackedTarget | null {
    const node = shown?.nodes.find(({ nodeId }) => nodeId === id);
    if (node !== undefined) {
      return targetOf(node);
    }
    return isBreachNodeKind(kind)
      ? { kind, id, name: t(`breach.${kind}`), level: null, takesPlug: true }
      : null;
  }

  function goTo(nodeId: string) {
    const { place: current, onPlace: go } = latest.current;
    go({ ...current, nodeId, view: 'received', fileId: null });
  }

  function hack(target: HackedTarget, running: string | null) {
    hacking.play(target, running, () => goTo(target.id));
  }

  async function open(node: BreachNode) {
    setRefusal(null);
    if (node.isOpen) {
      goTo(node.nodeId);
      return;
    }
    if (node.open === null) {
      hack(targetOf(node), null);
      return;
    }
    setIsOpening(true);
    try {
      await openNode(client, node.open);
      if (latest.current.isShown) {
        goTo(node.nodeId);
      }
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (latest.current.isShown && !isLostAccess(code)) {
        setRefusal(code);
        refresh();
      }
    } finally {
      setIsOpening(false);
    }
  }

  const isSearching = shownSearch !== '';
  return (
    <TitledPanel title={t('breach.nodes')} className="network-panel">
      {hacking.isIdle && (
        <RunningChallengeOffer
          challengesHref={challengesHref}
          nameOf={(target) => knownTarget(target)?.name ?? null}
          isLostAccess={isLostAccess}
          onContinue={({ target, href: running }) => {
            const known = knownTarget(target);
            if (known !== null) {
              hack(known, running);
            }
          }}
        />
      )}
      {refusal !== null && (
        <StatusMessage kind="error">
          <p>{t(errorMessageKey(refusal))}</p>
        </StatusMessage>
      )}
      {failure !== null && <LoadFailure code={failure} onRetry={refresh} />}
      {failure === null && shown === null && <LoadingLine />}
      {shown !== null && (
        <>
          {(isSearching || text !== '' || shown.nodes.length > 0) && (
            <HudField label={t('breach.searchNodes')}>
              <input
                type="search"
                autoComplete="off"
                value={text}
                onChange={(event) => setText(event.currentTarget.value)}
              />
            </HudField>
          )}
          {shown.nodes.length === 0 ? (
            <p role="status">{t(isSearching ? 'common.noResults' : 'breach.noNodes')}</p>
          ) : (
            <ul className="node-list hud-arrivals" aria-label={t('breach.nodes')}>
              {shown.nodes.map((node) => (
                <li key={node.nodeId}>
                  <NodeRow node={node} disabled={isOpening} onClick={() => void open(node)} />
                  {node.cooldownSeconds !== null && (
                    // A wait that the server still rounds up to a second starts again with each answer.
                    <ChallengeCooldown
                      key={reading}
                      seconds={node.cooldownSeconds}
                      onOver={refresh}
                    />
                  )}
                </li>
              ))}
            </ul>
          )}
          <ListPaging page={shown} linkTo={(pageNumber) => nodeSearch({ ...place, pageNumber })} />
        </>
      )}
    </TitledPanel>
  );
}

function targetOf({ kind, nodeId, label, protectionLevel }: BreachNode): HackedTarget {
  return { kind, id: nodeId, name: label, level: protectionLevel, takesPlug: true };
}

function NodeRow({
  node,
  disabled,
  onClick,
}: {
  readonly node: BreachNode;
  readonly disabled: boolean;
  readonly onClick: () => void;
}) {
  const { t } = useLocale();
  return (
    <button
      type="button"
      className="node-row hud-cut hud-frame hud-inset"
      disabled={disabled}
      onClick={onClick}
    >
      <span className="node-row-label">{node.label}</span>
      <span className="node-row-kind">{t(`breach.${node.kind}`)}</span>
      <NodeMark node={node} />
    </button>
  );
}

function NodeMark({ node }: { readonly node: BreachNode }) {
  const { t } = useLocale();
  if (node.isOpen) {
    return node.isProtected ? (
      <LockMark isOpen>{t('breach.open')}</LockMark>
    ) : (
      <span className="lock-mark lock-mark-open">{t('breach.open')}</span>
    );
  }
  if (!node.isProtected) {
    return null;
  }
  return node.protectionLevel === null ? (
    <LockMark>{t('datapadReader.locked')}</LockMark>
  ) : (
    <EncryptionMark level={node.protectionLevel} />
  );
}
