// @vitest-environment jsdom
import { describe, expect, it } from 'vitest';
import { buildSceneDocument, SYLVA_LIVING_WORLD_VARIANTS } from './SylvaLivingWorldScene';

const approvedHashes = new Set([
  "'sha256-riitXBKGtl5y5ccA7GF6ccqJuwEVP5tm8j0ff/fbw9U='",
  "'sha256-il9ySZA7VNMPefcIaZ0v7S1qHQdBpM1BN30fAbtaInE='",
  "'sha256-OSBXF+BoTHodQOT2rLWwGkoDHMk1CYxMnuylH/SPWiA='",
  "'sha256-Oi1Aoc2dTI+k4YIl8vlwy9EoJDu0aWu68u4BU3jlMbQ='",
  "'sha256-yTmZICE51USAqoOySEbNR6J0E7xAlbISCVna+5wC+7A='",
  "'sha256-KRUAEY8h6/RXd0oImeERd9IIQ2ApvzHCb6/qibFWups='",
  "'sha256-xp5ftji3uD1Irjj6poQbxgjD0ZcRY+02hvHy1CH4dwk='",
  "'sha256-M/QWKAFhB9oOsWUhBMOsOHczvQ+x2gVu1lJIvJ4WSAg='",
  "'sha256-x/CCKpEjscW1kLsy04G09YwzhfMygOpfX6LlQ1ewLhY='",
  "'sha256-MSyPxWc+jemr+yT2ziC6EDWkqOU2OCDJ6uazYFfvcpo='",
  "'sha256-qPmo2VeCQAcBx+rgjOe88wvVx2/0daF+kWvfv8lxIJM='",
]);

describe('Release B decorative scene CSP', () => {
  it('allows only exact hashes for every supported scene and motion mode', async () => {
    const expected = new Set<string>();
    for (const variant of SYLVA_LIVING_WORLD_VARIANTS) {
      for (const reducedMotion of [false, true]) {
        const source = buildSceneDocument(reducedMotion, variant);
        const document = new DOMParser().parseFromString(source, 'text/html');
        const scripts = [...document.scripts]
          .filter((script) => !script.hasAttribute('src'))
          .map((script) => script.textContent ?? '')
          .filter((body) => body.trim().length > 0);

        expect(scripts.length, `${variant}, reducedMotion=${reducedMotion}`).toBeGreaterThan(0);

        for (const script of scripts) {
          const digestBytes = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(script));
          const digest = btoa(String.fromCharCode(...new Uint8Array(digestBytes)));
          expected.add(`'sha256-${digest}'`);
        }
      }
    }

    expect([...expected].sort()).toEqual([...approvedHashes].sort());
  });
});
