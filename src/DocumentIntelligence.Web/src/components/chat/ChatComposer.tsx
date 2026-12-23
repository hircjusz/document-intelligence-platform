import { useDocument } from '../../api/queries';
import { ArrowUpIcon, DocumentIcon, FolderIcon } from '../icons';
import { QUESTION_MAX_LENGTH, submitOnEnter } from '../questions/questionInput';
import type { ChatState } from './useChat';

/** The question box, under a line that says which documents the answer comes from. */
export function ChatComposer({ chat, documentId }: { chat: ChatState; documentId: string | null }) {
  const ask = () => chat.ask(documentId);

  return (
    <form
      className="flex shrink-0 flex-col gap-2 border-t border-line bg-white px-4 pt-3 pb-3.5"
      onSubmit={(e) => {
        e.preventDefault();
        ask();
      }}
    >
      {documentId ? (
        <DocumentScope id={documentId} />
      ) : (
        <p className="flex items-center gap-1.5 text-[13px] text-muted">
          <FolderIcon size={15} className="shrink-0" />
          Answers from all documents
        </p>
      )}
      <div className="flex items-end gap-2 rounded-[10px] border border-line-strong py-[5px] pr-[5px] pl-3 focus-within:outline-2 focus-within:outline-offset-2 focus-within:outline-accent">
        <textarea
          autoFocus
          aria-label="Your question"
          rows={1}
          maxLength={QUESTION_MAX_LENGTH}
          value={chat.draft}
          onChange={(e) => chat.setDraft(e.target.value)}
          onKeyDown={(e) => submitOnEnter(e, ask)}
          placeholder={chat.turns.length > 0 ? 'Ask a follow-up' : 'Ask a question'}
          className="field-sizing-content max-h-40 min-h-11 min-w-0 flex-1 resize-none bg-transparent py-[11px] text-[15px] leading-[22px] outline-none"
        />
        <button
          type="submit"
          aria-label="Ask"
          disabled={chat.pending !== null || !chat.draft.trim()}
          className="flex h-11 w-11 shrink-0 items-center justify-center rounded-lg bg-accent text-white hover:bg-accent-hover disabled:opacity-50 disabled:hover:bg-accent"
        >
          <ArrowUpIcon />
        </button>
      </div>
      <p className="text-xs text-muted">Written by AI and can be wrong. Check it against the pages.</p>
    </form>
  );
}

function DocumentScope({ id }: { id: string }) {
  const title = useDocument(id).data?.title;
  return (
    <p className="flex items-center gap-1.5 text-[13px] text-accent">
      <DocumentIcon size={15} className="shrink-0" />
      <span className="min-w-0 truncate">
        Answers only from <b className="font-semibold">{title ?? 'this document'}</b>
      </span>
    </p>
  );
}
