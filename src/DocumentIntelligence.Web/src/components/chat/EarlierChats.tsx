import { useChats } from '../../api/queries';
import { groupChats } from '../../lib/chats';
import { plural } from '../../lib/format';

/** The user's latest chats by day; opening one continues it. */
export function EarlierChats({ onOpen }: { onOpen: (id: string) => void }) {
  const chats = useChats();

  return (
    <>
      <div className="flex min-h-0 flex-1 flex-col gap-[18px] overflow-auto overscroll-contain px-4 py-5">
        {chats.isPending && <p className="text-sm text-muted">Loading…</p>}
        {chats.isError && (
          <p role="alert" className="card p-4 text-sm text-danger-text">
            Your chats could not be loaded. Try again later.
          </p>
        )}
        {chats.data?.length === 0 && <p className="text-[15px] text-muted">No chats yet.</p>}
        {groupChats(chats.data ?? []).map((group) => (
          <section key={group.name} className="flex flex-col gap-1.5">
            <h3 className="text-[13px] font-semibold text-muted">{group.name}</h3>
            {group.chats.map((chat) => (
              <button
                key={chat.id}
                type="button"
                onClick={() => onOpen(chat.id)}
                className="flex flex-col gap-[3px] rounded-[10px] border border-line bg-white px-3.5 py-[11px] text-left hover:bg-hover"
              >
                <span className="max-w-full text-[15px] leading-[1.35] font-semibold break-words text-accent">
                  {chat.title}
                </span>
                <span className="text-[13px] text-muted">
                  {plural(chat.questions, 'question')} · {chat.when}
                </span>
              </button>
            ))}
          </section>
        ))}
      </div>
      <p className="shrink-0 border-t border-line bg-white px-5 py-3.5 text-[13px] leading-[1.45] text-muted">
        Only you can see your chats. A chat is deleted 30 days after its last question.
      </p>
    </>
  );
}
