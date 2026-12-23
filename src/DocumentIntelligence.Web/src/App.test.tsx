import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { fakeFetch, FormDataRequest, invoice, workspace } from './test/fakeApi';
import { renderApp } from './test/renderApp';

describe('sign-in', () => {
  it('shows the sign-in screen first and the documents after development sign-in', async () => {
    const api = fakeFetch(workspace([invoice]));
    renderApp(api.fetch, { signedIn: false });
    expect(screen.getByRole('link', { name: 'Can’t sign in? Get help' })).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: 'Continue as local developer' }));

    expect(await screen.findByRole('button', { name: 'Faktura FV 118' })).toBeInTheDocument();
  });

  it('shows the access-denied state with the user ID when the API refuses the user', async () => {
    const problem = { title: 'No access to this workspace', status: 403, userId: 'oid-42' };
    const api = fakeFetch(
      () =>
        new Response(JSON.stringify(problem), {
          status: 403,
          headers: { 'content-type': 'application/problem+json' },
        }),
    );
    renderApp(api.fetch);

    expect(await screen.findByText(/doesn’t have access to this workspace/)).toBeInTheDocument();
    expect(screen.getByText('oid-42')).toBeInTheDocument();
  });

  it('returns to the sign-in screen after sign-out', async () => {
    renderApp(fakeFetch(workspace([invoice])).fetch);
    await screen.findByRole('button', { name: 'Faktura FV 118' });

    await userEvent.click(screen.getAllByRole('button', { name: 'Sign out' })[0]!);

    expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument();
    expect(screen.queryByText('Faktura FV 118')).not.toBeInTheDocument();
  });
});

describe('documents', () => {
  it('shows the empty state without documents', async () => {
    renderApp(fakeFetch(workspace([])).fetch);
    expect(await screen.findByRole('heading', { name: 'No documents yet' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Upload your first document' })).toBeInTheDocument();
  });

  it('sorts by name through the header and marks it with aria-sort', async () => {
    const api = fakeFetch(workspace([invoice]));
    renderApp(api.fetch);
    await screen.findByRole('button', { name: 'Faktura FV 118' });

    await userEvent.click(screen.getByRole('button', { name: /^Name/ }));

    await waitFor(() =>
      expect(screen.getByRole('columnheader', { name: /Name/ })).toHaveAttribute('aria-sort', 'ascending'),
    );
    const last = api.calls.filter((c) => c.path === '/api/documents').at(-1)!;
    expect(last.search.get('sort')).toBe('title');
    expect(last.search.get('direction')).toBe('asc');
  });

  it('filters by status', async () => {
    const api = fakeFetch(workspace([invoice]));
    renderApp(api.fetch);
    await screen.findByRole('button', { name: 'Faktura FV 118' });

    await userEvent.selectOptions(screen.getByLabelText('Status'), 'failed');

    await waitFor(() => expect(api.calls.at(-1)!.search.get('status')).toBe('failed'));
  });

  it('opens details with the text and highlights the hit from search', async () => {
    const api = fakeFetch(
      workspace([invoice], (call) =>
        call.path === '/api/documents/d-1/search'
          ? { query: 'płatności', pages: [{ page: 1, matchCount: 1, matches: [{ start: 7, length: 9 }] }] }
          : undefined,
      ),
    );
    renderApp(api.fetch, { path: '/documents/d-1?hl=p%C5%82atno%C5%9Bci' });

    const details = await screen.findByRole('article', { name: 'Document details' });
    expect(await within(details).findByText('płatności', { selector: 'mark' })).toBeInTheDocument();
    expect(within(details).getByText('Recognized as')).toBeInTheDocument();
    expect(within(details).getByText('uploaded by you', { exact: false })).toBeInTheDocument();
  });

  it('opens a document on its own page and goes back to the same filters', async () => {
    renderApp(fakeFetch(workspace([invoice])).fetch, { path: '/?status=completed&sort=title' });
    await userEvent.click(await screen.findByRole('button', { name: 'Faktura FV 118' }));

    expect(await screen.findByRole('heading', { name: 'Faktura FV 118', level: 1 })).toHaveFocus();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole('link', { name: 'All documents' }));

    expect(await screen.findByRole('table')).toBeInTheDocument();
    expect(screen.queryByRole('article', { name: 'Document details' })).not.toBeInTheDocument();
    expect(window.location.pathname + window.location.search).toBe('/?status=completed&sort=title');
  });

  it('returns to the list after deleting the open document', async () => {
    const api = fakeFetch(
      workspace([invoice], (call) => (call.method === 'DELETE' ? new Response(null, { status: 204 }) : undefined)),
    );
    renderApp(api.fetch, { path: '/documents/d-1' });
    const details = await screen.findByRole('article', { name: 'Document details' });
    await userEvent.click(await within(details).findByRole('button', { name: 'Delete' }));

    expect(await screen.findByRole('heading', { name: 'Documents' })).toBeInTheDocument();
    expect(await screen.findByRole('button', { name: 'Undo' })).toBeInTheDocument();
  });

  it('deletes with Undo', async () => {
    const api = fakeFetch(
      workspace([invoice], (call) => {
        if (call.method === 'DELETE') return new Response(null, { status: 204 });
        if (call.path.endsWith('/restore')) return { id: 'd-1' };
        return undefined;
      }),
    );
    renderApp(api.fetch);
    await userEvent.click(await screen.findByRole('button', { name: 'Actions for Faktura FV 118' }));
    await userEvent.click(screen.getByRole('button', { name: 'Delete' }));

    await userEvent.click(await screen.findByRole('button', { name: 'Undo' }));

    await waitFor(() => expect(api.calls.some((c) => c.path === '/api/documents/d-1/restore')).toBe(true));
    expect(api.calls.some((c) => c.method === 'DELETE' && c.path === '/api/documents/d-1')).toBe(true);
  });
});

describe('upload', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('flags unsupported files, needs titles and reports skipped files', async () => {
    vi.stubGlobal('Request', FormDataRequest);
    const api = fakeFetch(
      workspace([invoice], (call) =>
        call.method === 'POST' && call.path === '/api/documents'
          ? new Response(JSON.stringify({ documentId: 'd-2', status: 'Queued' }), {
              status: 202,
              headers: { 'content-type': 'application/json' },
            })
          : undefined,
      ),
    );
    renderApp(api.fetch);
    await userEvent.click(await screen.findByRole('button', { name: 'Upload' }));
    const dialog = screen.getByRole('dialog');

    // The browser's file picker would hide the .zip; a drop would not, so keep it.
    await userEvent
      .setup({ applyAccept: false })
      .upload(within(dialog).getByLabelText('Choose files to upload'), [
        new File(['%PDF-1.4'], 'faktura_2026-03.pdf', { type: 'application/pdf' }),
        new File(['PK'], 'archive.zip', { type: 'application/zip' }),
      ]);

    expect(within(dialog).getByText(/not supported: use PDF, PNG, JPG or TIFF/)).toBeInTheDocument();
    const title = within(dialog).getByLabelText('Title');
    expect(title).toHaveValue('faktura 2026 03');
    await userEvent.clear(title);
    expect(within(dialog).getByRole('button', { name: 'Upload 1 file' })).toBeDisabled();
    await userEvent.type(title, 'Faktura marzec');
    await userEvent.click(within(dialog).getByRole('button', { name: 'Upload 1 file' }));

    expect(await screen.findByText('1 file uploaded. Extracting text… 1 file was skipped.')).toBeInTheDocument();
    const upload = api.calls.find((c) => c.method === 'POST' && c.path === '/api/documents')!;
    expect(upload.request.headers.get('Idempotency-Key')).toBeTruthy();
    const form = (upload.request as unknown as FormDataRequest).body as FormData;
    expect(form.get('title')).toBe('Faktura marzec');
  });
});

describe('search', () => {
  it('searches on Enter, shows page and match counts, and Esc returns to the list', async () => {
    const api = fakeFetch(
      workspace([invoice], (call) =>
        call.path === '/api/search'
          ? {
              query: call.search.get('q'),
              total: 1,
              page: 1,
              pageSize: 25,
              items: [
                {
                  documentId: 'd-1',
                  title: 'Faktura FV 118',
                  category: { id: 'c-inv', name: 'Invoices' },
                  page: 3,
                  matchCount: 2,
                  snippet: {
                    text: 'Termin płatności 14 dni',
                    highlights: [{ start: 7, length: 9 }],
                    truncatedStart: false,
                    truncatedEnd: false,
                  },
                  pages: [{ page: 3, matchCount: 2 }],
                },
              ],
              categoryCounts: [{ categoryId: 'c-inv', name: 'Invoices', count: 1 }],
            }
          : undefined,
      ),
    );
    renderApp(api.fetch);
    await screen.findByRole('button', { name: 'Faktura FV 118' });
    const box = screen.getByLabelText('Search text in all documents');

    await userEvent.click(box);
    expect(screen.getByRole('heading', { name: 'Documents' })).toBeInTheDocument();
    await userEvent.type(box, 'platnosci{Enter}');

    expect(await screen.findByText('Invoices · page 3 · 2 matches')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Faktura FV 118' })).toHaveAttribute('href', '/documents/d-1?hl=platnosci');

    await userEvent.type(box, '{Escape}');
    expect(await screen.findByRole('heading', { name: 'Documents' })).toBeInTheDocument();
    expect(box).toHaveValue('');
  });

  it('explains zero results', async () => {
    const api = fakeFetch(
      workspace([invoice], (call) =>
        call.path === '/api/search'
          ? { query: 'zzz', total: 0, page: 1, pageSize: 25, items: [], categoryCounts: [] }
          : undefined,
      ),
    );
    renderApp(api.fetch, { path: '/search?q=zzz' });
    expect(await screen.findByText(/Try a shorter phrase or a single word/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Check document statuses' })).toBeInTheDocument();
  });
});

describe('search by meaning', () => {
  const answers = (searchByMeaning: boolean, search?: () => Response) =>
    fakeFetch(
      workspace([invoice], (call) => {
        if (call.path === '/api/features') return { searchByMeaning };
        if (call.path !== '/api/search') return undefined;
        if (search) return search();
        return {
          query: call.search.get('q'),
          total: 1,
          page: 1,
          pageSize: 20,
          items: [
            {
              documentId: 'd-1',
              title: 'Faktura FV 118',
              category: { id: 'c-inv', name: 'Invoices' },
              page: 2,
              matchCount: 0,
              snippet: { text: 'Najemca płaci czynsz', highlights: [], truncatedStart: true, truncatedEnd: true },
              pages: [{ page: 2, matchCount: 0 }],
            },
          ],
          categoryCounts: [{ categoryId: 'c-inv', name: 'Invoices', count: 1 }],
        };
      }),
    );
  const searches = (api: ReturnType<typeof fakeFetch>) => api.calls.filter((c) => c.path === '/api/search');

  it('switches modes in the URL, searches on Enter only and opens the result at its page', async () => {
    const api = answers(true);
    renderApp(api.fetch, { path: '/search?q=czynsz' });

    await userEvent.click(await screen.findByRole('button', { name: 'By meaning' }));

    expect(await screen.findByText('Closest documents for “czynsz”')).toBeInTheDocument();
    expect(window.location.search).toBe('?q=czynsz&mode=meaning');
    expect(screen.getByText('Invoices · page 2')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Faktura FV 118' })).toHaveAttribute('href', '/documents/d-1?at=2');

    const before = searches(api).length;
    const box = screen.getByLabelText('Search text in all documents');
    await userEvent.type(box, ' za lokal');
    await new Promise((resolve) => setTimeout(resolve, 400)); // longer than the typing pause
    expect(searches(api)).toHaveLength(before);
    await userEvent.type(box, '{Enter}');
    expect(await screen.findByText('Closest documents for “czynsz za lokal”')).toBeInTheDocument();
    expect(searches(api).at(-1)!.search.get('mode')).toBe('meaning');
  });

  it('hides the switch when the feature is off', async () => {
    const api = answers(false);
    renderApp(api.fetch, { path: '/search?q=czynsz' });

    expect(await screen.findByText('1 result for “czynsz”')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'By meaning' })).not.toBeInTheDocument();
  });

  it('offers exact words when search by meaning does not answer', async () => {
    const api = answers(
      true,
      () => new Response('{"status":503}', { status: 503, headers: { 'content-type': 'application/problem+json' } }),
    );
    renderApp(api.fetch, { path: '/search?q=czynsz&mode=meaning' });

    expect(await screen.findByRole('alert')).toHaveTextContent('switch to exact words');
    expect(screen.getByRole('button', { name: 'Exact words' })).toBeInTheDocument();
  });

  it('scrolls to the page of the result', async () => {
    const scrolledTo: string[] = [];
    vi.spyOn(Element.prototype, 'scrollIntoView').mockImplementation(function (this: Element) {
      scrolledTo.push(this.textContent ?? '');
    });
    const api = fakeFetch(
      workspace([invoice], (call) =>
        call.path.endsWith('/text')
          ? [
              { page: 1, text: 'Pierwsza' },
              { page: 2, text: 'Druga' },
            ]
          : undefined,
      ),
    );
    renderApp(api.fetch, { path: '/documents/d-1?at=2' });

    await screen.findByText('Druga');
    expect(scrolledTo).toEqual(['page 2Druga']);
    vi.restoreAllMocks();
  });
});

describe('ask', () => {
  const found = {
    question: 'Ile wynosi kaucja?',
    answer: 'Kaucja wynosi 4000 zł.',
    sources: [
      {
        documentId: 'd-1',
        title: 'Umowa najmu',
        page: 2,
        excerpt: { text: 'Kaucja: 4000 zł', highlights: [], truncatedStart: false, truncatedEnd: true },
      },
    ],
  };
  const answers = (reply: () => unknown, questions = true) =>
    fakeFetch(
      workspace([invoice], (call) => {
        if (call.path === '/api/features') return { searchByMeaning: true, questions };
        return call.path === '/api/questions' ? reply() : undefined;
      }),
    );
  const asked = (api: ReturnType<typeof fakeFetch>) => api.calls.filter((c) => c.path === '/api/questions');
  const problem = (status: number, detail: string) =>
    new Response(JSON.stringify({ status, detail }), {
      status,
      headers: { 'content-type': 'application/problem+json' },
    });

  it('answers on Enter, links the source page and keeps the answer when coming back', async () => {
    const api = answers(() => found);
    renderApp(api.fetch);

    await userEvent.click((await screen.findAllByRole('link', { name: 'Ask' }))[0]!);
    const box = screen.getByLabelText('Your question');
    await userEvent.type(box, 'Ile wynosi kaucja?');
    expect(asked(api)).toHaveLength(0);
    await userEvent.type(box, '{Enter}');

    expect(await screen.findByText('Kaucja wynosi 4000 zł.')).toBeInTheDocument();
    expect(await asked(api)[0]!.request.json()).toEqual({ question: 'Ile wynosi kaucja?', categoryId: null });
    const source = screen.getByRole('link', { name: 'Umowa najmu' });
    expect(source).toHaveAttribute('href', '/documents/d-1?at=2');

    await userEvent.click(source);
    await waitFor(() => expect(window.location.pathname).toBe('/documents/d-1'));
    window.history.back();
    expect(await screen.findByText('Kaucja wynosi 4000 zł.')).toBeInTheDocument();
    expect(asked(api)).toHaveLength(1);
  });

  it('says when the documents hold no answer', async () => {
    const api = answers(() => ({ question: 'x', answer: null, sources: [] }));
    renderApp(api.fetch, { path: '/ask?q=x' });

    expect(await screen.findByText('Not found in your documents.')).toBeInTheDocument();
    expect(screen.queryByText('Sources')).not.toBeInTheDocument();
  });

  it('explains the question limit and other failures, and asks again on request', async () => {
    let reply: unknown = problem(429, 'You can ask 60 questions an hour. Try again later.');
    const api = answers(() => reply);
    renderApp(api.fetch, { path: '/ask?q=x' });
    expect(await screen.findByRole('alert')).toHaveTextContent('60 questions an hour');

    reply = problem(503, 'internal detail');
    await userEvent.click(screen.getByRole('button', { name: 'Ask' }));
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('could not be answered right now'));

    reply = new Response(
      JSON.stringify({ status: 400, errors: { question: ['A safety filter blocked this question.'] } }),
      {
        status: 400,
        headers: { 'content-type': 'application/problem+json' },
      },
    );
    await userEvent.click(screen.getByRole('button', { name: 'Ask' }));
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('safety filter blocked'));

    reply = found;
    await userEvent.click(screen.getByRole('button', { name: 'Ask' }));
    expect(await screen.findByText('Kaucja wynosi 4000 zł.')).toBeInTheDocument();
    expect(asked(api)).toHaveLength(4);
  });

  it('is hidden and asks nothing when the feature is off', async () => {
    const api = answers(() => found, false);
    renderApp(api.fetch, { path: '/ask?q=x' });

    expect(await screen.findByText('Questions are not switched on in this installation.')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Ask' })).not.toBeInTheDocument();
    expect(asked(api)).toHaveLength(0);
  });
});

describe('chat', () => {
  const chatId = 'c-1';
  const turn = (question: string, answer: string | null, documentId: string | null = null) => ({
    question,
    documentId,
    answer,
    sources: answer
      ? [
          {
            documentId: 'd-1',
            title: 'Umowa najmu',
            page: 3,
            excerpt: { text: 'Kaucja', highlights: [], truncatedStart: false, truncatedEnd: false },
          },
        ]
      : [],
  });
  const chatApi = (reply: (body: { question: string }) => unknown, chat = true) => {
    const bodies: unknown[] = [];
    const api = fakeFetch(
      workspace([invoice], (call) => {
        if (call.path === '/api/features') return { searchByMeaning: true, questions: true, chat };
        if (call.path === '/api/chats' && call.method === 'GET')
          return [{ id: chatId, title: 'Jaka kaucja?', updatedAt: '2026-12-01T10:00:00Z', questions: 2 }];
        if (call.path === `/api/chats/${chatId}`)
          return {
            id: chatId,
            title: 'Jaka kaucja?',
            updatedAt: '2026-12-01T10:00:00Z',
            turns: [turn('Jaka kaucja?', '4000 zł')],
          };
        return undefined;
      }),
    );
    // The body can only be read asynchronously, so POST is answered here.
    const fetch = (async (input: Request) => {
      if (input.method !== 'POST' || !input.url.endsWith('/api/chats')) return api.fetch(input);
      const body = (await input.json()) as { question: string };
      bodies.push(body);
      const result = await reply(body);
      return result instanceof Response ? result : Response.json(result);
    }) as typeof globalThis.fetch;
    return { fetch, bodies };
  };
  const openChat = async () => userEvent.click(await screen.findByRole('button', { name: 'Chat' }));
  const ask = (text: string) => userEvent.type(screen.getByLabelText('Your question'), `${text}{Enter}`);

  it('keeps asking in the same chat, links the pages and survives closing', async () => {
    const api = chatApi(({ question }) => ({ chatId, turn: turn(question, `Odpowiedź: ${question}`) }));
    renderApp(api.fetch);

    await openChat();
    expect(screen.getByLabelText('Your question')).toHaveFocus();
    await ask('Jaka kaucja?');
    expect(await screen.findByText('Odpowiedź: Jaka kaucja?')).toBeInTheDocument();
    await ask('A kiedy zwrot?');
    expect(await screen.findByText('Odpowiedź: A kiedy zwrot?')).toBeInTheDocument();
    expect(api.bodies).toEqual([
      { question: 'Jaka kaucja?', chatId: null, documentId: null },
      { question: 'A kiedy zwrot?', chatId, documentId: null },
    ]);
    expect(screen.getAllByRole('link', { name: 'Umowa najmu page 3' })[0]).toHaveAttribute(
      'href',
      '/documents/d-1?at=3',
    );

    await userEvent.keyboard('{Escape}');
    expect(screen.getByRole('button', { name: 'Chat' })).toHaveFocus();
    await openChat();
    expect(screen.getByText('Odpowiedź: Jaka kaucja?')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'New chat' }));
    expect(screen.queryByText('Odpowiedź: Jaka kaucja?')).not.toBeInTheDocument();
  });

  it('answers only from the open document', async () => {
    const api = chatApi(({ question }) => ({ chatId, turn: turn(question, null, 'd-1') }));
    renderApp(api.fetch, { path: '/documents/d-1' });

    await openChat();
    const chat = screen.getByRole('complementary', { name: 'Chat' });
    await waitFor(() => expect(chat).toHaveTextContent('Answers only from Faktura FV 118'));
    await ask('Jaka kaucja?');

    expect(await screen.findByText('Not found in this document.')).toBeInTheDocument();
    expect(api.bodies).toEqual([{ question: 'Jaka kaucja?', chatId: null, documentId: 'd-1' }]);
  });

  it('gives a failed question back', async () => {
    const api = chatApi(() => new Response(null, { status: 503 }));
    renderApp(api.fetch);

    await openChat();
    await ask('Jaka kaucja?');

    expect(await screen.findByRole('alert')).toHaveTextContent('could not be answered right now');
    expect(screen.getByLabelText('Your question')).toHaveValue('Jaka kaucja?');
    expect(api.bodies).toHaveLength(1);
  });

  it('leaves a late answer out of a new chat', async () => {
    let answer: (reply: unknown) => void;
    const api = chatApi(() => new Promise((resolve) => (answer = resolve)));
    renderApp(api.fetch);

    await openChat();
    await ask('Jaka kaucja?');
    await waitFor(() => expect(api.bodies).toHaveLength(1));
    await userEvent.click(screen.getByRole('button', { name: 'New chat' }));
    answer!({ chatId, turn: turn('Jaka kaucja?', '4000 zł') });

    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(screen.queryByText('4000 zł')).not.toBeInTheDocument();
    expect(screen.getByText('Ask about your documents')).toBeInTheDocument();
  });

  it('continues an earlier chat', async () => {
    const api = chatApi(({ question }) => ({ chatId, turn: turn(question, 'W 30 dni') }));
    renderApp(api.fetch);

    await openChat();
    await userEvent.click(screen.getByRole('button', { name: 'Earlier chats' }));
    await userEvent.click(await screen.findByRole('button', { name: /Jaka kaucja\?.*2 questions/ }));
    expect(await screen.findByText('4000 zł')).toBeInTheDocument();
    await ask('A kiedy zwrot?');

    expect(await screen.findByText('W 30 dni')).toBeInTheDocument();
    expect(screen.getByText('4000 zł')).toBeInTheDocument();
    expect(api.bodies).toEqual([{ question: 'A kiedy zwrot?', chatId, documentId: null }]);
  });

  it('is hidden when the feature is off', async () => {
    renderApp(chatApi(() => undefined, false).fetch);

    expect((await screen.findAllByRole('link', { name: 'Ask' }))[0]).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Chat' })).not.toBeInTheDocument();
  });
});

describe('categories', () => {
  it('shows a duplicate name error inline', async () => {
    const problem = {
      title: 'Invalid',
      status: 400,
      errors: { name: ['A category named "Invoices" already exists.'] },
    };
    const api = fakeFetch(
      workspace([invoice], (call) =>
        call.method === 'POST' && call.path === '/api/categories'
          ? new Response(JSON.stringify(problem), {
              status: 400,
              headers: { 'content-type': 'application/problem+json' },
            })
          : undefined,
      ),
    );
    renderApp(api.fetch, { path: '/categories' });
    expect(await screen.findByText('faktura, NIP')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Remove Other' })).not.toBeInTheDocument();

    await userEvent.type(screen.getByLabelText('Name'), 'invoices');
    await userEvent.click(screen.getByRole('button', { name: 'Add category' }));

    expect(await screen.findByText('A category named "Invoices" already exists.')).toBeInTheDocument();
  });
});
