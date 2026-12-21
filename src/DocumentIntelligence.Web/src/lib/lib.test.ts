import { describe, expect, it } from 'vitest';
import { checkFile, MAX_FILE_BYTES, parseList, titleFromFileName } from './files';
import { confidenceLabel, formatSize } from './format';
import { highlightTerm, segments } from './highlight';

const file = (name: string, size: number, type = '') => {
  const f = new File(['x'], name, { type });
  Object.defineProperty(f, 'size', { value: size });
  return f;
};

describe('files', () => {
  it('accepts the supported types and rejects others, too large or empty files', () => {
    expect(checkFile(file('a.pdf', 10))).toBeNull();
    expect(checkFile(file('scan.TIFF', 10))).toBeNull();
    expect(checkFile(file('photo', 10, 'image/jpeg'))).toBeNull();
    expect(checkFile(file('archive.zip', 10))).toBe('type');
    expect(checkFile(file('big.pdf', MAX_FILE_BYTES + 1))).toBe('size');
    expect(checkFile(file('empty.pdf', 0))).toBe('empty');
  });

  it('prefills the title from the file name', () => {
    expect(titleFromFileName('faktura_2026-03-FV-118.pdf')).toBe('faktura 2026 03 FV 118');
    expect(titleFromFileName('no-extension')).toBe('no extension');
  });

  it('splits comma-separated lists without blanks or repeats', () => {
    expect(parseList(' client Kowalski, 2026,, 2026 ,CLIENT kowalski ')).toEqual(['client Kowalski', '2026']);
  });
});

describe('format', () => {
  it('formats sizes', () => {
    expect(formatSize(512)).toBe('512 B');
    expect(formatSize(482113)).toBe('471 KB');
    expect(formatSize(5 * 1024 * 1024)).toBe('5.0 MB');
  });

  it('labels confidence in words and percent', () => {
    expect(confidenceLabel(0.82)).toBe('high confidence · 82%');
    expect(confidenceLabel(0.2)).toBe('low confidence · 20%');
    expect(confidenceLabel(null)).toBe('');
  });
});

describe('highlight', () => {
  it('splits text by match offsets', () => {
    expect(segments('Termin płatności: 14 dni', [{ start: 7, length: 9 }])).toEqual([
      { text: 'Termin ', hit: false },
      { text: 'płatności', hit: true },
      { text: ': 14 dni', hit: false },
    ]);
  });

  it('ignores overlapping and out-of-range spans', () => {
    expect(
      segments('abcdef', [
        { start: 4, length: 1 },
        { start: 0, length: 2 },
        { start: 1, length: 2 },
        { start: 10, length: 2 },
      ]),
    ).toEqual([
      { text: 'ab', hit: true },
      { text: 'cd', hit: false },
      { text: 'e', hit: true },
      { text: 'f', hit: false },
    ]);
  });

  it('drops quotes from the term to highlight', () => {
    expect(highlightTerm('"termin płatności" ')).toBe('termin płatności');
  });
});
