import { useSearchParams } from 'react-router';
import { ApiError } from '../api/client';
import { useAnswer, useFeatures } from '../api/queries';
import { AnswerView } from '../components/questions/AnswerView';
import { QuestionForm } from '../components/questions/QuestionForm';

function messageOf(error: Error): string {
  const known = error instanceof ApiError && (error.status === 429 ? error.message : error.fieldErrors().question);
  return known || 'The question could not be answered right now. Try again later.';
}

/** Questions about the documents (SRCH-8). The question is in the URL, so Back from a source shows the answer again. */
export function AskPage() {
  const [params, setParams] = useSearchParams();
  const q = params.get('q')?.trim() ?? '';
  const features = useFeatures();
  const off = features.data?.questions === false;
  const answer = useAnswer(features.isPending || off ? '' : q);

  return (
    <div className="flex max-w-[880px] flex-col gap-4">
      <div className="flex flex-col gap-1">
        <h1 className="text-[28px] font-semibold tracking-[-0.01em]">Ask</h1>
        <p className="text-[15px] text-muted">
          Ask about the content of your documents. The answer names the pages it comes from.
        </p>
      </div>
      {off ? (
        <p className="card p-4 text-sm text-ink-2">Questions are not switched on in this installation.</p>
      ) : (
        <>
          <QuestionForm
            key={q}
            initial={q}
            busy={answer.isFetching}
            onAsk={(question) => (question === q ? void answer.refetch() : setParams({ q: question }))}
          />
          <span className="text-sm text-muted" aria-live="polite">
            {answer.isFetching && 'Reading your documents. This can take up to a minute.'}
          </span>
          {answer.isError && !answer.isFetching && (
            <div role="alert" className="card p-4 text-sm text-danger-text">
              {messageOf(answer.error)}
            </div>
          )}
          {answer.data && !answer.isFetching && !answer.isError && <AnswerView answer={answer.data} />}
        </>
      )}
    </div>
  );
}
