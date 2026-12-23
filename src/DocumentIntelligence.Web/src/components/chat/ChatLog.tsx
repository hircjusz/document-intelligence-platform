import { useEffect, useRef } from 'react';
import { Link } from 'react-router';
import type { ChatTurn } from '../../api/types';
import { messageOf } from '../questions/messageOf';
import type { ChatState } from './useChat';

/** Questions and answers of the open chat, scrolled to the newest. */
export function ChatLog({ chat, onOpenSource }: { chat: ChatState; onOpenSource: () => void }) {
  const { turns, loading, pending, error } = chat;
  const log = useRef<HTMLDivElement>(null);
  const empty = turns.length === 0 && !loading && !pending && !error;

  useEffect(() => {
    if (log.current) log.current.scrollTop = log.current.scrollHeight;
  }, [turns.length, pending, error]);

  return (
    <div
      ref={log}
      role="log"
      aria-label="Conversation"
      tabIndex={0}
      className="flex min-h-0 flex-1 flex-col gap-[18px] overflow-auto overscroll-contain px-4 py-5"
    >
      {empty && (
        <div className="mt-auto flex flex-col gap-1">
          <p className="text-lg font-semibold">Ask about your documents</p>
          <p className="text-[15px] leading-normal text-muted">
            Each answer links to the pages it comes from. You can keep asking about the same thing.
          </p>
        </div>
      )}
      {loading && <p className="text-sm text-muted">Opening the chat…</p>}
      {turns.map((turn, i) => (
        <Turn key={i} turn={turn} onOpenSource={onOpenSource} />
      ))}
      {pending && (
        <>
          <Question text={pending} />
          <p className="text-sm text-muted">Reading your documents. This can take up to a minute.</p>
        </>
      )}
      {error && !pending && (
        <p role="alert" className="card p-4 text-sm text-danger-text">
          {messageOf(error)}
        </p>
      )}
    </div>
  );
}

function Turn({ turn, onOpenSource }: { turn: ChatTurn; onOpenSource: () => void }) {
  return (
    <>
      <Question text={turn.question} />
      {turn.answer === null ? (
        <NotFound inDocument={turn.documentId !== null} />
      ) : (
        <div className="flex flex-col gap-2">
          <p className="text-[15px] leading-[1.55] break-words whitespace-pre-wrap">{turn.answer}</p>
          <ul aria-label="Sources" className="flex flex-col gap-1.5">
            {turn.sources.map((source) => (
              <li key={`${source.documentId}-${source.page}`}>
                <Link
                  to={`/documents/${source.documentId}?at=${source.page}`}
                  onClick={onOpenSource}
                  className="flex min-h-11 items-center justify-between gap-3 rounded-lg border border-line bg-white px-3 py-1.5 text-sm font-semibold no-underline hover:bg-hover"
                >
                  <span className="min-w-0 break-words">{source.title}</span>{' '}
                  <span className="shrink-0 font-mono text-xs font-normal text-muted">page {source.page}</span>
                </Link>
              </li>
            ))}
          </ul>
        </div>
      )}
    </>
  );
}

function Question({ text }: { text: string }) {
  return (
    <p className="max-w-[85%] self-end rounded-[14px] rounded-br bg-accent px-3.5 py-2.5 text-[15px] leading-[1.45] break-words whitespace-pre-wrap text-white">
      {text}
    </p>
  );
}

function NotFound({ inDocument }: { inDocument: boolean }) {
  return (
    <div className="text-[15px] leading-[1.55]">
      <p className="font-semibold">{inDocument ? 'Not found in this document.' : 'Not found in your documents.'}</p>
      <p className="text-muted">
        {inDocument
          ? 'To ask about all documents, go back to the list.'
          : 'Try other words or a more specific question.'}
      </p>
    </div>
  );
}
