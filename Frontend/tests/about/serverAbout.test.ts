import { describe, expect, it } from 'vitest';
import { readServerAbout } from '../../src/about/serverAbout';
import { helpRelation, licenseRelation, sourceCodeRelation } from '../../src/api/siren';

describe('readServerAbout', () => {
  it.each(['javascript:alert(1)', 'data:text/html,hi', '/relative/path', 'not a url'])(
    'leaves out a link to %s, which is not a web page',
    (href) => {
      const about = readServerAbout({
        links: [{ rel: [helpRelation], href, title: 'User guide' }],
      });

      expect(about.links).toEqual([]);
    },
  );

  it('leaves out a link without a title', () => {
    const about = readServerAbout({
      links: [{ rel: [helpRelation], href: 'https://example.test/wiki' }],
    });

    expect(about.links).toEqual([]);
  });

  it('orders the links as source code, user guide, licence text, whatever the server order', () => {
    const about = readServerAbout({
      links: [
        { rel: [licenseRelation], href: 'https://example.test/licence', title: 'Licence text' },
        { rel: [helpRelation], href: 'https://example.test/wiki', title: 'User guide' },
        { rel: [sourceCodeRelation], href: 'https://example.test/', title: 'Source code' },
      ],
    });

    expect(about.links.map(({ title }) => title)).toEqual([
      'Source code',
      'User guide',
      'Licence text',
    ]);
  });
});
