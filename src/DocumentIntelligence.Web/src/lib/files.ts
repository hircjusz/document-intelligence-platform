// Client-side upload checks (UPL-4); the API checks the same rules by content signature (UPL-5).

export const MAX_FILE_BYTES = 50 * 1024 * 1024;
export const ACCEPT = '.pdf,.png,.jpg,.jpeg,.tif,.tiff';
const EXTENSIONS = new Set(['pdf', 'png', 'jpg', 'jpeg', 'tif', 'tiff']);
const TYPES = new Set(['application/pdf', 'image/png', 'image/jpeg', 'image/tiff']);

export type FileProblem = 'type' | 'size' | 'empty';

export function checkFile(file: File): FileProblem | null {
  const extension = file.name.includes('.') ? file.name.split('.').pop()!.toLowerCase() : '';
  if (!EXTENSIONS.has(extension) && !TYPES.has(file.type)) {
    return 'type';
  }
  if (file.size > MAX_FILE_BYTES) {
    return 'size';
  }
  if (file.size === 0) {
    return 'empty';
  }
  return null;
}

export function problemText(problem: FileProblem): string {
  switch (problem) {
    case 'type':
      return 'not supported: use PDF, PNG, JPG or TIFF';
    case 'size':
      return 'too large: max 50 MB';
    case 'empty':
      return 'empty file';
  }
}

/** "faktura_2026-03-FV-118.pdf" → "faktura 2026 03 FV 118" (UPL-2). */
export function titleFromFileName(name: string): string {
  const base = name.includes('.') ? name.slice(0, name.lastIndexOf('.')) : name;
  return base.replace(/[_-]+/g, ' ').replace(/\s+/g, ' ').trim().slice(0, 200);
}

/** Comma-separated tags or keywords, trimmed, without empty or repeated (case-insensitive) entries. */
export function parseList(text: string): string[] {
  const seen = new Set<string>();
  const tags: string[] = [];
  for (const raw of text.split(',')) {
    const tag = raw.trim();
    if (tag && !seen.has(tag.toLowerCase())) {
      seen.add(tag.toLowerCase());
      tags.push(tag);
    }
  }
  return tags;
}
