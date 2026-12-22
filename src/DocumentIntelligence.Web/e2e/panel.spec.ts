import { expect, test } from '@playwright/test';
import { onePagePdf, uniqueWord } from './pdf';

// Stage 1 acceptance in the panel: sign in, upload a PDF, wait for Completed, search for a
// phrase from it and open the hit with the phrase highlighted.
test('sign in, upload a PDF, wait for Completed, search and open the hit', async ({ page }) => {
  const marker = uniqueWord();
  const title = `E2E invoice ${marker}`;

  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
  await page.getByRole('button', { name: 'Continue as local developer' }).click();
  await expect(page.getByRole('heading', { name: 'Documents', level: 1 })).toBeVisible();

  await page.getByRole('button', { name: 'Upload', exact: true }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel('Choose files to upload').setInputFiles({
    name: 'e2e-invoice.pdf',
    mimeType: 'application/pdf',
    buffer: onePagePdf(`Faktura testowa ${marker} termin platnosci 14 dni`),
  });
  await dialog.getByLabel('Title').fill(title);
  await dialog.getByRole('button', { name: 'Upload 1 file' }).click();
  await expect(page.getByRole('status')).toContainText('1 file uploaded');

  // The list polls while the document is Queued or Processing (DOC-6): no reload needed.
  const row = page.getByRole('row').filter({ hasText: title });
  await expect(row.getByText('Completed')).toBeVisible({ timeout: 180_000 });

  const search = page.getByLabel('Search text in all documents');
  await search.fill(marker);
  await search.press('Enter');
  await expect(page.getByRole('heading', { name: 'Search' })).toBeVisible();
  const result = page.getByRole('listitem').filter({ hasText: title });
  // Full-text indexing is asynchronous: a Completed document can take a few seconds to become searchable.
  await expect(async () => {
    await page.reload();
    await expect(result).toContainText('page 1', { timeout: 3_000 });
  }).toPass({ timeout: 60_000 });
  await expect(result.locator('mark')).toHaveText(marker);

  await result.getByRole('link', { name: title }).click();
  const details = page.getByRole('article', { name: 'Document details' });
  await expect(details.getByRole('heading', { name: title })).toBeVisible();
  const hit = details.locator('mark').first();
  await expect(hit).toHaveText(marker);
  await expect(hit).toBeInViewport();

  // Clean up so repeated runs start from the same list.
  await details.getByRole('button', { name: 'Delete' }).click();
  await expect(page.getByRole('status')).toContainText('deleted');
});
