// One date format everywhere (requirements Q1 default): "21 Dec 2026, 09:20" in the user's time zone.
const dateTime = new Intl.DateTimeFormat('en-GB', {
  day: 'numeric',
  month: 'short',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
});

export function formatDateTime(value: string | Date): string {
  return dateTime.format(typeof value === 'string' ? new Date(value) : value);
}

export function formatSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }
  if (bytes < 1024 * 1024) {
    return `${Math.round(bytes / 1024)} KB`;
  }
  const mb = bytes / (1024 * 1024);
  return `${mb < 10 ? mb.toFixed(1) : Math.round(mb)} MB`;
}

export function plural(count: number, one: string, many = `${one}s`): string {
  return `${count} ${count === 1 ? one : many}`;
}

/** File format label from the content type, falling back to the file extension. */
export function formatLabel(contentType: string, fileName: string): string {
  const known: Record<string, string> = {
    'application/pdf': 'PDF',
    'image/png': 'PNG',
    'image/jpeg': 'JPG',
    'image/tiff': 'TIFF',
  };
  return known[contentType] ?? (fileName.split('.').pop() ?? '').toUpperCase();
}

export function confidenceLabel(confidence: number | null | undefined): string {
  if (confidence == null) {
    return '';
  }
  const percent = Math.round(confidence * 100);
  const word = confidence >= 0.75 ? 'high' : confidence >= 0.4 ? 'medium' : 'low';
  return `${word} confidence · ${percent}%`;
}
