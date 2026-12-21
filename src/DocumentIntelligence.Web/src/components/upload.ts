import { createContext, useContext } from 'react';

export interface UploadRequest {
  files?: File[];
  /** Title for a single replacement file ("Upload a sharper scan"). */
  title?: string;
  categoryId?: string;
}

export const UploadContext = createContext<((request?: UploadRequest) => void) | null>(null);

export function useUpload(): (request?: UploadRequest) => void {
  const open = useContext(UploadContext);
  if (!open) {
    throw new Error('useUpload needs an UploadContext provider.');
  }
  return open;
}
