import { useApi } from '../api/ApiContext';
import { useInvalidateDocuments } from '../api/queries';
import { useToast } from './toast';

/** Row and details actions (DOC-5, DOC-8, DET-4), with toasts for their results. */
export function useDocumentActions() {
  const api = useApi();
  const toast = useToast();
  const invalidate = useInvalidateDocuments();

  return {
    async download(id: string, fallbackName: string) {
      try {
        const { blob, fileName } = await api.downloadOriginal(id);
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName ?? fallbackName;
        document.body.appendChild(link);
        link.click();
        link.remove();
        window.setTimeout(() => URL.revokeObjectURL(url), 10_000);
      } catch {
        toast({ message: 'The original file could not be downloaded. Try again.', kind: 'error' });
      }
    },

    async reprocess(id: string, title: string) {
      try {
        await api.reprocess(id);
        await invalidate();
        toast({ message: `“${title}” is queued again. Extracting text…` });
      } catch {
        toast({ message: `“${title}” could not be queued again. Try again.`, kind: 'error' });
      }
    },

    /** Soft delete with Undo in the toast for 8 seconds (DOC-8). */
    async remove(id: string, title: string, after?: () => void) {
      try {
        await api.deleteDocument(id);
      } catch {
        toast({ message: `“${title}” could not be deleted. Try again.`, kind: 'error' });
        return;
      }
      after?.();
      await invalidate();
      toast({
        message: `“${title}” deleted.`,
        durationMs: 8000,
        action: {
          label: 'Undo',
          onClick: async () => {
            try {
              await api.restoreDocument(id);
              await invalidate();
              toast({ message: `“${title}” is back.` });
            } catch {
              toast({ message: `“${title}” could not be restored.`, kind: 'error' });
            }
          },
        },
      });
    },
  };
}
