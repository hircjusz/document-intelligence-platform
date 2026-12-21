// Saves the running API's OpenAPI document as openapi/v1.json (without the "servers" entry,
// which depends on the host), so `npm run api:generate` can regenerate the typed client.
// Usage: dotnet run --project src/DocumentIntelligence.Api (Development), then
//   npm run api:fetch [-- http://localhost:5000]
import { writeFile } from 'node:fs/promises';

const base = process.argv[2] ?? process.env.API_BASE_URL ?? 'http://localhost:5000';
const response = await fetch(new URL('/openapi/v1.json', base));
if (!response.ok) {
  console.error(`GET ${base}/openapi/v1.json answered ${response.status}`);
  process.exit(1);
}
const document = await response.json();
delete document.servers;
await writeFile(new URL('../openapi/v1.json', import.meta.url), JSON.stringify(document, null, 2) + '\n');
console.log('openapi/v1.json updated');
