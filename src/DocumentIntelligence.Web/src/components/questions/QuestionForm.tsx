import { useState } from 'react';

/** The API's limit for a question. */
const MAX_LENGTH = 500;

/** The question box. Asks on the button or Enter only, because every question is a paid call. */
export function QuestionForm({
  initial,
  busy,
  onAsk,
}: {
  initial: string;
  busy: boolean;
  onAsk: (question: string) => void;
}) {
  const [text, setText] = useState(initial);

  function submit() {
    if (text.trim() && !busy) onAsk(text.trim());
  }

  return (
    <form
      className="flex flex-col gap-2"
      onSubmit={(e) => {
        e.preventDefault();
        submit();
      }}
    >
      <label htmlFor="question" className="label">
        Your question
      </label>
      <textarea
        id="question"
        rows={3}
        maxLength={MAX_LENGTH}
        value={text}
        onChange={(e) => setText(e.target.value)}
        onKeyDown={(e) => {
          if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
            e.preventDefault();
            submit();
          }
        }}
        placeholder="For example: Ile wynosi kaucja w umowie najmu?"
        className="field h-auto py-2.5"
      />
      <button type="submit" disabled={busy || !text.trim()} className="btn-primary self-start">
        {busy ? 'Reading…' : 'Ask'}
      </button>
    </form>
  );
}
