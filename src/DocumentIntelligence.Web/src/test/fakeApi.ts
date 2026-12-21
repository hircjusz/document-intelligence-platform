import type { Category, DocumentDetails, DocumentListItem } from '../api/types';

export const categories: Category[] = [
  { id: 'c-inv', name: 'Invoices', keywords: ['faktura', 'NIP'], isBuiltIn: false, documentCount: 1 },
  { id: 'c-other', name: 'Other', keywords: [], isBuiltIn: true, documentCount: 0 },
];

export const invoice: DocumentListItem = {
  id: 'd-1',
  title: 'Faktura FV 118',
  status: 'Completed',
  category: { id: 'c-inv', name: 'Invoices' },
  pageCount: 2,
  uploadedAt: '2026-12-20T10:15:00Z',
};

export function detailsOf(item: DocumentListItem): DocumentDetails {
  return {
    id: item.id,
    title: item.title,
    status: item.status,
    failure: null,
    category: item.category ? { ...item.category, source: 'auto', confidence: 0.8 } : null,
    language: 'pl',
    tags: [],
    originalFileName: 'faktura.pdf',
    contentType: 'application/pdf',
    sizeBytes: 1000,
    pageCount: item.pageCount,
    uploadedBy: 'local-developer',
    uploadedAt: item.uploadedAt,
    processedAt: null,
  };
}

export interface Call {
  method: string;
  path: string;
  search: URLSearchParams;
  request: Request;
}

type Handler = (call: Call) => unknown | Response | undefined;

/** A fetch that answers API calls from a handler (JSON bodies) and records every call. */
export function fakeFetch(handler: Handler) {
  const calls: Call[] = [];
  const fetchFn = (async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = input instanceof Request ? input : new Request(input, init);
    const url = new URL(request.url);
    const call = { method: request.method, path: url.pathname, search: url.searchParams, request };
    calls.push(call);
    const result = handler(call);
    if (result instanceof Response) return result;
    if (result === undefined) return new Response(null, { status: 404 });
    return new Response(JSON.stringify(result), { status: 200, headers: { 'content-type': 'application/json' } });
  }) as typeof fetch;
  return { fetch: fetchFn, calls };
}

export function listOf(items: DocumentListItem[]) {
  return {
    items,
    total: items.length,
    page: 1,
    pageSize: 25,
    counts: {
      status: {
        all: items.length,
        completed: items.filter((i) => i.status === 'Completed').length,
        processing: items.filter((i) => i.status === 'Queued' || i.status === 'Processing').length,
        failed: items.filter((i) => i.status === 'Failed').length,
      },
      categories: categories.map((c) => ({ categoryId: c.id, name: c.name, count: c.documentCount })),
    },
  };
}

/** Default answers for a workspace holding the given documents. */
export function workspace(items: DocumentListItem[], extra?: Handler): Handler {
  return (call) => {
    const answer = extra?.(call);
    if (answer !== undefined) return answer;
    if (call.path === '/api/categories') return categories;
    if (call.path === '/api/documents' && call.method === 'GET') return listOf(items);
    const match = /^\/api\/documents\/([^/]+)$/.exec(call.path);
    if (match && call.method === 'GET') {
      const item = items.find((i) => i.id === match[1]);
      return item ? detailsOf(item) : undefined;
    }
    if (call.path.endsWith('/text')) return [{ page: 1, text: 'Termin płatności: 14 dni' }];
    return undefined;
  };
}

/**
 * Stand-in for Request in jsdom tests that send FormData: Node's Request cannot read jsdom's
 * File objects, so this one keeps the body as given (install with vi.stubGlobal('Request', ...)).
 */
export class FormDataRequest {
  readonly url: string;
  readonly method: string;
  readonly headers: Headers;
  readonly body: unknown;

  constructor(url: string | URL, init: RequestInit = {}) {
    this.url = String(url);
    this.method = init.method ?? 'GET';
    this.headers = new Headers(init.headers);
    this.body = init.body;
  }

  clone() {
    return this;
  }
}
