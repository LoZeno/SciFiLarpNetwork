import { useState } from 'react';
import type { IdentifiedCard } from './cardIdentification';

/** The picture of what is on a card; one that cannot be loaded is left out. */
export function CardPicture({
  card: { name, pictureAddress },
}: {
  readonly card: Pick<IdentifiedCard, 'name' | 'pictureAddress'>;
}) {
  const [hasFailed, setHasFailed] = useState(false);
  return pictureAddress === null || hasFailed ? null : (
    <img
      className="content-picture"
      src={pictureAddress}
      alt={name}
      onError={() => setHasFailed(true)}
    />
  );
}
