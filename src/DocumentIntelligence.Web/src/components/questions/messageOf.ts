import { ApiError } from '../../api/client';

/** What to tell the user about a question that got no answer: the reasons they can act on, otherwise a general one. */
export function messageOf(error: Error): string {
  const known =
    error instanceof ApiError &&
    (error.status === 429 || error.status === 404 ? error.message : error.fieldErrors().question);
  return known || 'The question could not be answered right now. Try again later.';
}
