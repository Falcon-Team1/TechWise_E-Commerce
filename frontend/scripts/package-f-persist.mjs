import { readFile, writeFile } from 'node:fs/promises';

const API = 'http://localhost:5080';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';
const previous = JSON.parse(await readFile(`${out}/package-f-storage.json`, 'utf8'));

const signIn = async (email) => {
  const response = await fetch(`${API}/api/v1/auth/sign-in`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password: 'Demo1234!' }),
  });
  if (!response.ok) throw new Error(`sign-in ${email} ${response.status}`);
  return response.json();
};

const seller = await signIn(previous.accounts.seller);

const evidenceResponse = await fetch(
  `${API}/api/v1/marketplace/listings/${previous.evidence.listingId}/evidence/${previous.evidence.evidenceId}/file`,
  { headers: { Authorization: `Bearer ${seller.accessToken}` } },
);
const evidenceBytes = evidenceResponse.ok ? Buffer.from(await evidenceResponse.arrayBuffer()) : null;

const photoResponse = await fetch(
  `${API}/api/v1/marketplace/listings/${previous.evidence.listingId}/photos/${previous.photoIds.private}/file`,
  { headers: { Authorization: `Bearer ${seller.accessToken}` } },
);
const photoBytes = photoResponse.ok ? Buffer.from(await photoResponse.arrayBuffer()) : null;

const result = {
  checkedAt: new Date().toISOString(),
  evidenceAfterRestart: {
    status: evidenceResponse.status,
    contentType: evidenceResponse.headers.get('content-type'),
    sizeBytes: evidenceBytes?.length ?? null,
    matchesStoredSize: evidenceBytes?.length === previous.evidence.downloadedSizeBytes,
    isJpeg: evidenceBytes ? evidenceBytes.subarray(0, 3).toString('hex') === 'ffd8ff' : false,
  },
  photoAfterRestart: {
    photoId: previous.photoIds.private,
    status: photoResponse.status,
    contentType: photoResponse.headers.get('content-type'),
    sizeBytes: photoBytes?.length ?? null,
    matchesStoredSize: photoBytes?.length === previous.evidence.storedSizeBytes,
    isJpeg: photoBytes ? photoBytes.subarray(0, 3).toString('hex') === 'ffd8ff' : false,
  },
};

console.log(JSON.stringify(result, null, 2));
await writeFile(`${out}/package-f-restart.json`, JSON.stringify(result, null, 2));

if (result.evidenceAfterRestart.status !== 200 || !result.evidenceAfterRestart.matchesStoredSize) {
  throw new Error('Evidence bytes did not survive the API restart.');
}
if (result.photoAfterRestart.status !== 200 || !result.photoAfterRestart.matchesStoredSize) {
  throw new Error('Photo bytes did not survive the API restart.');
}
