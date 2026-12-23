import { useState } from 'react';
import { useAskInChat, useChatTurns, useForgetChat } from '../../api/queries';

/** The open chat: its turns, the question being answered and the text in the box. Outlives closing the drawer. */
export function useChat() {
  const [chatId, setChatId] = useState<string | null>(null);
  const [draft, setDraft] = useState('');
  const chat = useChatTurns(chatId);
  const asking = useAskInChat();
  const forget = useForgetChat();

  /** Opens an earlier chat, or starts a new one without an ID. An answer still on its way is kept in its own chat. */
  function open(id: string | null) {
    if (id) forget(id);
    asking.reset();
    setDraft('');
    setChatId(id);
  }

  function ask(documentId: string | null) {
    const question = draft.trim();
    if (!question || asking.isPending || chat.isLoading) return;
    setDraft('');
    asking.mutate(
      { question, chatId, documentId },
      {
        onSuccess: (reply) => setChatId(reply.chatId),
        // Give the question back, unless the user has started another one.
        onError: () => setDraft((current) => current || question),
      },
    );
  }

  return {
    turns: chatId ? (chat.data?.turns ?? []) : [],
    loading: chat.isLoading,
    pending: asking.isPending ? asking.variables.question : null,
    error: asking.error ?? chat.error,
    draft,
    setDraft,
    open,
    ask,
  };
}

export type ChatState = ReturnType<typeof useChat>;
