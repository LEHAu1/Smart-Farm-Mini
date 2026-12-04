import { describe, expect, it } from 'vitest';
import innerGreenSource from './sources/inner-green-3d.html?raw';
import {
  buildSceneDocument,
  normalizeSceneLineEndings,
  type SylvaLivingWorldVariant,
} from './SylvaLivingWorldScene';

const sceneVariants: SylvaLivingWorldVariant[] = [
  'living-green',
  'sakura-sunset',
  'maple-autumn',
  'sequoia-mist',
];

const lineEndingCases = [
  ['LF', '\n'],
  ['CRLF', '\r\n'],
  ['CR', '\r'],
] as const;

function sourceWithLineEnding(lineEnding: string) {
  return normalizeSceneLineEndings(innerGreenSource).replace(/\n/g, lineEnding);
}

describe('Sylva scene source normalization', () => {
  it.each(lineEndingCases)('normalizes %s to LF', (_name, lineEnding) => {
    const normalized = normalizeSceneLineEndings(sourceWithLineEnding(lineEnding));

    expect(normalized).not.toContain('\r');
    expect(normalized).toContain('\n');
  });

  it.each(sceneVariants.flatMap((variant) =>
    lineEndingCases.map(([lineEndingName, lineEnding]) => [variant, lineEndingName, lineEnding] as const),
  ))('builds the %s scene from %s input', (variant, _lineEndingName, lineEnding) => {
    const documentSource = buildSceneDocument(false, variant, sourceWithLineEnding(lineEnding));

    expect(documentSource).toContain('<!DOCTYPE html>');
    expect(documentSource).toContain('<script data-threeui-three-runtime>');

    if (variant === 'sakura-sunset') {
      expect(documentSource).toContain('c2 < 5 && k < opt.flowers');
    } else if (variant === 'maple-autumn') {
      expect(documentSource).toContain('c2 < 4 && k < opt.flowers');
    } else if (variant === 'sequoia-mist') {
      expect(documentSource).toContain('c2 < 7 && k < opt.flowers');
    } else {
      expect(documentSource).toContain('c2 < 9 && k < opt.flowers');
    }
  });
});
