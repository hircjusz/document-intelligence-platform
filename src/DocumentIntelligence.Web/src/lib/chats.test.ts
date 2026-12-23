import { expect, it } from 'vitest';
import { groupChats } from './chats';

it('groups chats by calendar day, not by hours passed', () => {
  const at = (day: number, hour: number) => new Date(2026, 11, day, hour, 5).toISOString();
  const chats = [at(23, 0), at(22, 23), at(22, 0), at(21, 23)].map((updatedAt, i) => ({
    id: `${i}`,
    title: 'Czat',
    updatedAt,
    questions: 1,
  }));

  const groups = groupChats(chats, new Date(2026, 11, 23, 1, 0));

  expect(groups.map((g) => [g.name, ...g.chats.map((c) => c.when)])).toEqual([
    ['Today', '00:05'],
    ['Yesterday', '23:05', '00:05'],
    ['Earlier', '21 Dec'],
  ]);
});
