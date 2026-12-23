import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useApi } from './ApiContext';
import type { Chat, ChatRequest, DocumentList, DocumentStatus, ListParams, SearchMode } from './types';

/** How often lists and details refresh while a document is Queued or Processing (DOC-6). */
export const POLL_MS = 3000;

export const keys = {
  documents: ['documents'] as const,
  list: (p: ListParams) => ['documents', 'list', p] as const,
  document: (id: string) => ['documents', 'item', id] as const,
  text: (id: string) => ['documents', 'item', id, 'text'] as const,
  hits: (id: string, q: string) => ['documents', 'item', id, 'hits', q] as const,
  categories: ['categories'] as const,
  features: ['features'] as const,
  chats: ['chats'] as const,
  chat: (id: string) => ['chat', id] as const,
  answer: (question: string) => ['answer', question] as const,
  search: (q: string, mode: SearchMode, categoryId: string | undefined) =>
    ['search', mode, q, categoryId ?? ''] as const,
};

export const isBusy = (status: string) => status === 'Queued' || status === 'Processing';

export function useDocumentList(params: ListParams) {
  const api = useApi();
  return useQuery({
    queryKey: keys.list(params),
    queryFn: () => api.listDocuments(params),
    placeholderData: keepPreviousData,
    refetchInterval: (query) => {
      const data = query.state.data as DocumentList | undefined;
      return data?.items.some((d) => isBusy(d.status)) ? POLL_MS : false;
    },
  });
}

export function useDocument(id: string | undefined) {
  const api = useApi();
  return useQuery({
    queryKey: keys.document(id ?? ''),
    queryFn: () => api.getDocument(id!),
    enabled: !!id,
    refetchInterval: (query) => (query.state.data && isBusy(query.state.data.status) ? POLL_MS : false),
  });
}

export function useDocumentText(id: string | undefined, status: DocumentStatus | undefined) {
  const api = useApi();
  return useQuery({
    queryKey: keys.text(id ?? ''),
    queryFn: () => api.getText(id!),
    enabled: !!id && status === 'Completed',
  });
}

export function useDocumentHits(id: string | undefined, q: string, status: DocumentStatus | undefined) {
  const api = useApi();
  return useQuery({
    queryKey: keys.hits(id ?? '', q),
    queryFn: () => api.searchInDocument(id!, q),
    enabled: !!id && q.trim().length > 0 && status === 'Completed',
  });
}

export function useCategories() {
  const api = useApi();
  return useQuery({ queryKey: keys.categories, queryFn: () => api.listCategories() });
}

/** Optional features of the installation; they change only with a deployment. */
export function useFeatures() {
  const api = useApi();
  return useQuery({ queryKey: keys.features, queryFn: () => api.getFeatures(), staleTime: Infinity });
}

export function useSearch(q: string, mode: SearchMode, categoryId: string | undefined) {
  const api = useApi();
  const text = q.trim();
  return useQuery({
    queryKey: keys.search(text, mode, categoryId),
    queryFn: () => api.search(text, mode, categoryId),
    enabled: text.length > 0,
    // Results of the other mode would be shown under the wrong heading.
    placeholderData: (previous, query) => (query?.queryKey[1] === mode ? previous : undefined),
    // The API already waited and retried; exact words are one click away.
    ...(mode === 'meaning' && { retry: false }),
  });
}

/** Each question is a paid call: never repeated on its own, and kept until sign-out for coming back from a source. */
export function useAnswer(question: string) {
  const api = useApi();
  return useQuery({
    queryKey: keys.answer(question),
    queryFn: () => api.ask(question),
    enabled: question.length > 0,
    staleTime: Infinity,
    gcTime: Infinity,
    retry: false,
    retryOnMount: false,
    refetchOnReconnect: false,
  });
}

/** The user's latest chats, read again each time the list is opened. */
export function useChats() {
  const api = useApi();
  return useQuery({ queryKey: keys.chats, queryFn: () => api.listChats(), staleTime: 0 });
}

/** One chat with its turns. Answers are added by useAskInChat, so it is loaded only when opened from the list. */
export function useChatTurns(id: string | null) {
  const api = useApi();
  return useQuery({
    queryKey: keys.chat(id ?? ''),
    queryFn: () => api.getChat(id!),
    enabled: !!id,
    staleTime: Infinity,
  });
}

/** Drops the copy of a chat, so opening it shows questions asked in another tab too. */
export function useForgetChat() {
  const client = useQueryClient();
  return (id: string) => client.removeQueries({ queryKey: keys.chat(id) });
}

/** Asks in a chat, or starts one. A paid call, never repeated on its own. */
export function useAskInChat() {
  const api = useApi();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: ChatRequest) => api.askInChat(request),
    onSuccess: ({ chatId, turn }, request) => {
      client.setQueryData<Chat>(keys.chat(chatId), (chat) => {
        if (chat) return { ...chat, turns: [...chat.turns, turn] };
        // A chat that was left and dropped meanwhile is loaded whole when it is opened again.
        return request.chatId
          ? undefined
          : { id: chatId, title: turn.question, updatedAt: new Date().toISOString(), turns: [turn] };
      });
    },
  });
}

/** Invalidates everything a document change can affect: lists, details, counts and search. */
export function useInvalidateDocuments() {
  const client = useQueryClient();
  return () =>
    Promise.all([
      client.invalidateQueries({ queryKey: keys.documents }),
      client.invalidateQueries({ queryKey: keys.categories }),
      client.invalidateQueries({ queryKey: ['search'] }),
    ]);
}

export function useUpdateDocument() {
  const api = useApi();
  const invalidate = useInvalidateDocuments();
  return useMutation({
    mutationFn: (v: { id: string; categoryId?: string; title?: string; tags?: string[] }) =>
      api.updateDocument(v.id, { categoryId: v.categoryId, title: v.title, tags: v.tags }),
    onSuccess: invalidate,
  });
}
