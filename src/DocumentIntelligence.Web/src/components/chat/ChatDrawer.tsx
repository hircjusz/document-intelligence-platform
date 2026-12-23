import { useState, type ReactNode } from 'react';
import { useMatch } from 'react-router';
import { ArrowLeftIcon, ChatIcon, CloseIcon, HistoryIcon, PlusIcon } from '../icons';
import { ChatComposer } from './ChatComposer';
import { ChatLog } from './ChatLog';
import { EarlierChats } from './EarlierChats';
import { useChat } from './useChat';

const isPhone = () => window.matchMedia?.('(width < 47.5rem)').matches ?? false;

/**
 * Chat about the documents (SRCH-9), opened by a button on every page. Beside the page on wide screens,
 * over its edge on narrower ones and instead of it on phones, where Shell hides the page behind it.
 */
export function ChatDrawer() {
  const [view, setView] = useState<'closed' | 'chat' | 'earlier'>('closed');
  const [used, setUsed] = useState(false);
  const chat = useChat();
  const documentId = useMatch('/documents/:id')?.params.id ?? null;
  const close = () => setView('closed');

  if (view === 'closed') {
    return (
      <button
        type="button"
        // Focus comes back here when the drawer closes.
        autoFocus={used}
        onClick={() => {
          setUsed(true);
          setView('chat');
        }}
        className="fixed right-8 bottom-7 z-20 flex h-13 items-center gap-2.5 rounded-full bg-ink px-5 text-[15px] font-semibold text-white shadow-[0_6px_18px_rgba(28,27,25,0.22)] hover:bg-ink-2 max-md:right-4 max-md:bottom-4"
      >
        <ChatIcon />
        Chat
      </button>
    );
  }

  return (
    <aside
      id="chat"
      aria-label="Chat"
      onKeyDown={(e) => {
        if (e.key === 'Escape') close();
      }}
      className="visible fixed inset-y-0 right-0 z-20 flex h-dvh w-[408px] shrink-0 flex-col border-l border-line-side bg-paper shadow-[-8px_0_24px_rgba(28,27,25,0.06)] max-md:w-full max-md:border-0 xl:sticky xl:top-0"
    >
      {view === 'chat' ? (
        <>
          <header className="flex h-15 shrink-0 items-center border-b border-line pr-2 pl-5">
            <h2 className="flex-1 text-[17px] font-semibold">Chat</h2>
            <HeaderButton label="New chat" icon={<PlusIcon />} text="New" onClick={() => chat.open(null)} />
            <HeaderButton
              label="Earlier chats"
              icon={<HistoryIcon />}
              text="Earlier"
              onClick={() => setView('earlier')}
            />
            <HeaderButton label="Close chat" icon={<CloseIcon />} onClick={close} />
          </header>
          <ChatLog chat={chat} onOpenSource={() => isPhone() && close()} />
          <ChatComposer chat={chat} documentId={documentId} />
        </>
      ) : (
        <>
          <header className="flex h-15 shrink-0 items-center gap-1 border-b border-line px-2">
            <HeaderButton label="Back to the chat" icon={<ArrowLeftIcon />} autoFocus onClick={() => setView('chat')} />
            <h2 className="flex-1 text-[17px] font-semibold">Earlier chats</h2>
            <HeaderButton label="Close chat" icon={<CloseIcon />} onClick={close} />
          </header>
          <EarlierChats
            onOpen={(id) => {
              chat.open(id);
              setView('chat');
            }}
          />
        </>
      )}
    </aside>
  );
}

function HeaderButton({
  label,
  icon,
  text,
  autoFocus,
  onClick,
}: {
  label: string;
  icon: ReactNode;
  text?: string;
  autoFocus?: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      aria-label={label}
      title={label}
      autoFocus={autoFocus}
      onClick={onClick}
      className={`flex h-11 min-w-11 items-center justify-center gap-1.5 rounded-lg text-sm text-ink-2 hover:bg-paper-2 ${text ? 'px-2.5' : ''}`}
    >
      {icon}
      {text}
    </button>
  );
}
