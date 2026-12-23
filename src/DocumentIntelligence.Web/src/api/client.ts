import createClient, { type Middleware } from 'openapi-fetch';
import type { paths } from './schema';
import type {
  Answer,
  Category,
  CategoryRequest,
  Chat,
  ChatReply,
  ChatRequest,
  ChatSummary,
  DocumentDetails,
  DocumentList,
  DocumentSearch,
  DocumentStatusView,
  ListParams,
  PageText,
  ProblemDetails,
  Features,
  SearchMode,
  SearchResponse,
  UploadInput,
} from './types';

/** An answer other than 2xx, with the API's RFC 9457 problem details when it sent them. */
export class ApiError extends Error {
  readonly status: number;
  readonly problem?: ProblemDetails;

  constructor(status: number, problem?: ProblemDetails) {
    super(problem?.detail ?? problem?.title ?? `The server answered ${status}.`);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
  }

  /** Field errors of a validation problem, flattened to one message per field. */
  fieldErrors(): Record<string, string> {
    const errors = this.problem?.errors ?? {};
    return Object.fromEntries(Object.entries(errors).map(([k, v]) => [k.toLowerCase(), v.join(' ')]));
  }
}

/** Title of the 403 problem the API sends to signed-in users who are not on the allowlist. */
export const ACCESS_DENIED_TITLE = 'No access to this workspace';

export interface ApiOptions {
  baseUrl: string;
  getAccessToken: () => Promise<string | null>;
  /** A signed-in user who is not allowlisted (403 "No access to this workspace"). */
  onAccessDenied: (userId: string | undefined) => void;
  /** The token was refused (401): the session ended or the token is for another audience. */
  onUnauthorized: () => void;
  fetch?: typeof fetch;
}

async function problemOf(response: Response): Promise<ProblemDetails | undefined> {
  const type = response.headers.get('content-type') ?? '';
  if (!type.includes('json')) {
    return undefined;
  }
  try {
    return (await response.clone().json()) as ProblemDetails;
  } catch {
    return undefined;
  }
}

function fileNameOf(response: Response): string | undefined {
  const header = response.headers.get('content-disposition') ?? '';
  const star = /filename\*=UTF-8''([^;]+)/i.exec(header);
  if (star?.[1]) {
    return decodeURIComponent(star[1]);
  }
  return /filename="?([^";]+)"?/i.exec(header)?.[1];
}

export type Api = ReturnType<typeof createApi>;

/** Typed client for the public API, generated from its OpenAPI document (openapi/v1.json). */
export function createApi(options: ApiOptions) {
  const client = createClient<paths>({ baseUrl: options.baseUrl, fetch: options.fetch });

  const auth: Middleware = {
    async onRequest({ request }) {
      const token = await options.getAccessToken();
      if (token) {
        request.headers.set('Authorization', `Bearer ${token}`);
      }
      return request;
    },
    async onResponse({ response }) {
      if (response.status === 401) {
        options.onUnauthorized();
      } else if (response.status === 403) {
        const problem = await problemOf(response);
        if (problem?.title === ACCESS_DENIED_TITLE) {
          options.onAccessDenied(problem.userId);
        }
      }
      return response;
    },
  };
  client.use(auth);

  async function unwrap<T>(call: Promise<{ data?: T; error?: unknown; response: Response }>): Promise<T> {
    const { data, error, response } = await call;
    if (!response.ok) {
      // openapi-fetch has already read the body: a JSON body arrives parsed as error.
      throw new ApiError(response.status, typeof error === 'object' && error ? (error as ProblemDetails) : undefined);
    }
    return data as T;
  }

  const byId = (id: string) => ({ params: { path: { id } } });

  return {
    listDocuments: (p: ListParams) =>
      unwrap<DocumentList>(
        client.GET('/api/documents', {
          params: {
            query: {
              status: p.status,
              categoryId: p.categoryId,
              sort: p.sort,
              direction: p.direction,
              page: p.page,
              pageSize: p.pageSize,
            },
          },
        }),
      ),
    getDocument: (id: string) => unwrap<DocumentDetails>(client.GET('/api/documents/{id}', byId(id))),
    getStatus: (id: string) => unwrap<DocumentStatusView>(client.GET('/api/documents/{id}/status', byId(id))),
    getText: (id: string) => unwrap<PageText[]>(client.GET('/api/documents/{id}/text', byId(id))),
    searchInDocument: (id: string, q: string) =>
      unwrap<DocumentSearch>(client.GET('/api/documents/{id}/search', { params: { path: { id }, query: { q } } })),
    updateDocument: (id: string, body: { title?: string; categoryId?: string; tags?: string[] }) =>
      unwrap<DocumentDetails>(
        client.PATCH('/api/documents/{id}', {
          ...byId(id),
          // Absent or null leaves a property unchanged.
          body: { title: body.title ?? null, categoryId: body.categoryId ?? null, tags: body.tags ?? null },
        }),
      ),
    reprocess: (id: string) => unwrap(client.POST('/api/documents/{id}/reprocess', byId(id))),
    deleteDocument: (id: string) => unwrap(client.DELETE('/api/documents/{id}', byId(id))),
    restoreDocument: (id: string) => unwrap<DocumentDetails>(client.POST('/api/documents/{id}/restore', byId(id))),

    /** Downloads the original file; the browser needs the bearer token, so it goes through fetch. */
    async downloadOriginal(id: string): Promise<{ blob: Blob; fileName?: string }> {
      const { data, response } = await client.GET('/api/documents/{id}/content', { ...byId(id), parseAs: 'blob' });
      if (!response.ok || !data) {
        throw new ApiError(response.status);
      }
      return { blob: data, fileName: fileNameOf(response) };
    },

    /** Uploads one file. Text fields go before the file part: the API streams the file as it reads. */
    upload: (input: UploadInput, idempotencyKey: string) =>
      unwrap(
        client.POST('/api/documents', {
          params: { header: { 'Idempotency-Key': idempotencyKey } },
          body: {
            title: input.title,
            categoryId: input.categoryId,
            tags: input.tags,
            language: input.language,
            file: input.file as unknown as string,
          },
          bodySerializer() {
            const form = new FormData();
            form.append('title', input.title);
            if (input.categoryId) {
              form.append('categoryId', input.categoryId);
            }
            for (const tag of input.tags) {
              form.append('tags', tag);
            }
            form.append('language', input.language);
            form.append('file', input.file, input.file.name);
            return form;
          },
        }),
      ),

    search: (q: string, mode: SearchMode, categoryId: string | undefined, page = 1) =>
      unwrap<SearchResponse>(client.GET('/api/search', { params: { query: { q, mode, categoryId, page } } })),

    ask: (question: string) => unwrap<Answer>(client.POST('/api/questions', { body: { question, categoryId: null } })),

    askInChat: (body: ChatRequest) => unwrap<ChatReply>(client.POST('/api/chats', { body })),
    listChats: () => unwrap<ChatSummary[]>(client.GET('/api/chats')),
    getChat: (id: string) => unwrap<Chat>(client.GET('/api/chats/{id}', byId(id))),

    getFeatures: () => unwrap<Features>(client.GET('/api/features')),

    listCategories: () => unwrap<Category[]>(client.GET('/api/categories')),
    createCategory: (body: CategoryRequest) => unwrap<Category>(client.POST('/api/categories', { body })),
    updateCategory: (id: string, body: CategoryRequest) =>
      unwrap<Category>(client.PUT('/api/categories/{id}', { ...byId(id), body })),
    deleteCategory: (id: string) => unwrap(client.DELETE('/api/categories/{id}', byId(id))),
  };
}
