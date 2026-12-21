// @vitest-environment node
import { describe, expect, it, vi } from 'vitest';
import { fakeFetch } from '../test/fakeApi';
import { ApiError, createApi } from './client';

function api(fetchFn: typeof fetch, token: string | null = 'token-1') {
  const onAccessDenied = vi.fn();
  const onUnauthorized = vi.fn();
  const client = createApi({
    baseUrl: 'http://api.test',
    getAccessToken: async () => token,
    onAccessDenied,
    onUnauthorized,
    fetch: fetchFn,
  });
  return { client, onAccessDenied, onUnauthorized };
}

describe('createApi', () => {
  it('sends the access token as a bearer token', async () => {
    const fake = fakeFetch(() => []);
    await api(fake.fetch).client.listCategories();
    expect(fake.calls[0]!.request.headers.get('Authorization')).toBe('Bearer token-1');
  });

  it('sends no Authorization header without a token (development mode)', async () => {
    const fake = fakeFetch(() => []);
    await api(fake.fetch, null).client.listCategories();
    expect(fake.calls[0]!.request.headers.has('Authorization')).toBe(false);
  });

  it('reports a user who is not on the allowlist and throws the problem', async () => {
    const problem = { title: 'No access to this workspace', status: 403, userId: 'oid-7' };
    const fake = fakeFetch(
      () =>
        new Response(JSON.stringify(problem), {
          status: 403,
          headers: { 'content-type': 'application/problem+json' },
        }),
    );
    const { client, onAccessDenied } = api(fake.fetch);
    await expect(client.listCategories()).rejects.toBeInstanceOf(ApiError);
    expect(onAccessDenied).toHaveBeenCalledWith('oid-7');
  });

  it('reports a refused token', async () => {
    const fake = fakeFetch(() => new Response(null, { status: 401 }));
    const { client, onUnauthorized } = api(fake.fetch);
    await expect(client.listCategories()).rejects.toMatchObject({ status: 401 });
    expect(onUnauthorized).toHaveBeenCalled();
  });

  it('exposes validation errors per field', async () => {
    const problem = { title: 'Invalid', status: 400, errors: { Name: ['A category named "X" already exists.'] } };
    const fake = fakeFetch(
      () =>
        new Response(JSON.stringify(problem), { status: 400, headers: { 'content-type': 'application/problem+json' } }),
    );
    const error = await api(fake.fetch)
      .client.createCategory({ name: 'X', keywords: [] })
      .catch((e: ApiError) => e);
    console.log('DBG', (error as ApiError).problem, error);
    expect((error as ApiError).fieldErrors()).toEqual({ name: 'A category named "X" already exists.' });
  });

  it('uploads text fields before the file, with repeated tags and an idempotency key', async () => {
    const fake = fakeFetch(() => ({ documentId: 'd-9', status: 'Queued' }));
    const file = new File(['%PDF-1.4'], 'faktura.pdf', { type: 'application/pdf' });
    await api(fake.fetch).client.upload(
      { file, title: 'Faktura', categoryId: 'c-inv', tags: ['a', 'b'], language: 'pl' },
      'key-1',
    );
    const request = fake.calls[0]!.request;
    expect(request.headers.get('Idempotency-Key')).toBe('key-1');
    const form = await request.formData();
    expect([...form.keys()]).toEqual(['title', 'categoryId', 'tags', 'tags', 'language', 'file']);
    expect(form.getAll('tags')).toEqual(['a', 'b']);
    expect((form.get('file') as File).name).toBe('faktura.pdf');
  });

  it('asks for the list with its filters', async () => {
    const fake = fakeFetch(() => ({}));
    await api(fake.fetch).client.listDocuments({
      status: 'failed',
      categoryId: 'c-inv',
      sort: 'title',
      direction: 'asc',
      page: 2,
      pageSize: 25,
    });
    expect(Object.fromEntries(fake.calls[0]!.search)).toEqual({
      status: 'failed',
      categoryId: 'c-inv',
      sort: 'title',
      direction: 'asc',
      page: '2',
      pageSize: '25',
    });
  });
});
