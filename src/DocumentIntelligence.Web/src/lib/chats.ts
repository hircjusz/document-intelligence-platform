import type { ChatSummary } from '../api/types';

const time = new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit' });
const day = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short' });

export interface ChatGroup {
  name: 'Today' | 'Yesterday' | 'Earlier';
  chats: (ChatSummary & { when: string })[];
}

/** Chats under Today, Yesterday and Earlier in the user's time zone, in the order given; empty groups are left out. */
export function groupChats(chats: ChatSummary[], now = new Date()): ChatGroup[] {
  const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
  const yesterday = new Date(now.getFullYear(), now.getMonth(), now.getDate() - 1);
  const groups: ChatGroup[] = [
    { name: 'Today', chats: [] },
    { name: 'Yesterday', chats: [] },
    { name: 'Earlier', chats: [] },
  ];
  for (const chat of chats) {
    const at = new Date(chat.updatedAt);
    const group = at >= today ? 0 : at >= yesterday ? 1 : 2;
    groups[group]!.chats.push({ ...chat, when: (group === 2 ? day : time).format(at) });
  }
  return groups.filter((group) => group.chats.length > 0);
}
