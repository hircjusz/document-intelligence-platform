import type { components } from './schema';

type Schemas = components['schemas'];

export type DocumentListItem = Schemas['DocumentListItemResponse'];
export type DocumentList = Schemas['DocumentListResponse'];
export type DocumentDetails = Schemas['DocumentDetailsResponse'];
export type DocumentStatusView = Schemas['DocumentStatusResponse'];
export type PageText = Schemas['PageTextResponse'];
export type DocumentSearch = Schemas['DocumentSearchResponse'];
export type TextSpan = Schemas['TextSpanResponse'];
export type Category = Schemas['CategoryResponse'];
export type CategoryRequest = Schemas['CategoryRequest'];
export type SearchMode = 'exact' | 'meaning';
export type Answer = Schemas['AnswerResponse'];
export type AnswerSource = Schemas['AnswerSourceResponse'];
export type ChatRequest = Schemas['ChatRequest'];
export type ChatReply = Schemas['ChatReplyResponse'];
export type Chat = Schemas['ChatResponse'];
export type ChatTurn = Schemas['ChatTurnResponse'];
export type ChatSummary = Schemas['ChatSummaryResponse'];
export type Features = Schemas['FeaturesResponse'];
export type SearchResponse = Schemas['SearchResponse'];
export type SearchResult = Schemas['SearchResultResponse'];
export type ProblemDetails = Schemas['ProblemDetails'] & { errors?: Record<string, string[]>; userId?: string };

export type DocumentStatus = 'Queued' | 'Processing' | 'Completed' | 'Failed';
export type StatusFilter = 'all' | 'completed' | 'processing' | 'failed';
export type DocumentSort = 'uploadedAt' | 'title';
export type SortDirection = 'asc' | 'desc';
export type DocumentLanguage = 'auto' | 'pl' | 'en';

export interface ListParams {
  status: StatusFilter;
  categoryId?: string;
  sort: DocumentSort;
  direction: SortDirection;
  page: number;
  pageSize: number;
}

export interface UploadInput {
  file: File;
  title: string;
  categoryId?: string;
  tags: string[];
  language: DocumentLanguage;
}
export type PageMatches = Schemas['PageMatchesResponse'];
