import { chromium } from 'playwright';
import { writeFile } from 'node:fs/promises';

const APP = 'http://localhost:5173';
const API = 'http://localhost:5080';
const out = 'D:/Projects/DEPI-Round5-Project/TechWise Web Application/docs/agent-progress/demo-sprint';
const PASSWORD = 'Demo1234!';
const EXIF_PROBE = 'GPSLatitude=30.0444';

const signIn = async (email) => {
  const response = await fetch(`${API}/api/v1/auth/sign-in`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password: PASSWORD }),
  });
  if (!response.ok) throw new Error(`sign-in ${email} ${response.status}: ${await response.text()}`);
  return response.json();
};

const auth = (session) => ({ Authorization: `Bearer ${session.accessToken}` });

const myListings = async (session) => {
  const response = await fetch(`${API}/api/v1/marketplace/my-listings`, { headers: auth(session) });
  if (!response.ok) throw new Error(`my-listings ${response.status}: ${await response.text()}`);
  return response.json();
};

// A real JPEG from the browser canvas, then an APP1/EXIF segment is inserted after SOI. A compliant
// decoder ignores the segment and the server's re-encode must drop it.
const jpegWithExif = async (browser) => {
  const page = await browser.newPage();
  const base64 = await page.evaluate(() => {
    const canvas = document.createElement('canvas');
    canvas.width = 900;
    canvas.height = 700;
    const context = canvas.getContext('2d');
    const gradient = context.createLinearGradient(0, 0, 900, 700);
    gradient.addColorStop(0, '#0f766e');
    gradient.addColorStop(1, '#f59e0b');
    context.fillStyle = gradient;
    context.fillRect(0, 0, 900, 700);
    context.fillStyle = '#ffffff';
    context.font = 'bold 64px sans-serif';
    context.fillText('TECHWISE', 90, 360);
    return canvas.toDataURL('image/jpeg', 0.92).split(',')[1];
  });
  await page.close();

  const original = Buffer.from(base64, 'base64');
  const payload = Buffer.concat([
    Buffer.from('Exif\0\0', 'binary'),
    Buffer.from(`${EXIF_PROBE};GPSLongitude=31.2357;Make=TechWiseDemo;`, 'ascii'),
  ]);
  const length = payload.length + 2;
  const app1 = Buffer.concat([Buffer.from([0xff, 0xe1, length >> 8, length & 0xff]), payload]);

  return {
    original: Buffer.concat([original.subarray(0, 2), app1, original.subarray(2)]),
    probe: EXIF_PROBE,
  };
};

const uploadEvidence = async (session, listingId, bytes) => {
  const form = new FormData();
  form.append('file', new Blob([bytes], { type: 'image/jpeg' }), 'receipt-with-exif.jpg');
  form.append('evidenceTypeCode', 'Receipt');

  const response = await fetch(`${API}/api/v1/marketplace/listings/${listingId}/evidence/file`, {
    method: 'POST',
    headers: auth(session),
    body: form,
  });
  const body = await response.json().catch(() => null);

  return { status: response.status, body };
};

const uploadPhoto = async (session, listingId, bytes, fileName) => {
  const form = new FormData();
  form.append('file', new Blob([bytes], { type: 'image/jpeg' }), fileName);

  const response = await fetch(`${API}/api/v1/marketplace/listings/${listingId}/photos`, {
    method: 'POST',
    headers: auth(session),
    body: form,
  });
  const body = await response.json().catch(() => null);

  return { status: response.status, body };
};

const listPhotos = async (session, listingId) => {
  const response = await fetch(`${API}/api/v1/marketplace/listings/${listingId}/photos`, {
    headers: session ? auth(session) : {},
  });

  return { status: response.status, body: await response.json().catch(() => null) };
};

const fetchPhoto = async (session, listingId, photoId) => {
  const response = await fetch(
    `${API}/api/v1/marketplace/listings/${listingId}/photos/${photoId}/file`,
    { headers: session ? auth(session) : {} },
  );

  return {
    status: response.status,
    contentType: response.headers.get('content-type'),
    bytes: response.ok ? Buffer.from(await response.arrayBuffer()) : null,
  };
};

const browser = await chromium.launch({ headless: true });
const errors = [];

const seller = await signIn('layla.hassan@demo.techwise.dev');
const publicSeller = await signIn('nour.adel@demo.techwise.dev');

const laylaListings = await myListings(seller);
const privateListing = laylaListings.find((listing) => listing.statusCode === 'InReview');
if (!privateListing) throw new Error('Layla has no InReview listing for the private-photo check.');

const nourListings = await myListings(publicSeller);

// Prefer an already-published listing with a visible photo; otherwise publish the Eligible one.
let publicListing = null;
let publicPhotoSummary = null;

for (const listing of nourListings.filter((item) => item.statusCode === 'Active')) {
  const visible = await listPhotos(null, listing.resaleListingId);
  if ((visible.body?.length ?? 0) > 0) {
    publicListing = listing;
    publicPhotoSummary = visible.body[0];
    break;
  }
}

const publishable = publicListing
  ? null
  : nourListings.find((listing) => listing.statusCode === 'Eligible');

if (!publicListing && !publishable) {
  throw new Error('Nour has neither a live listing with a photo nor an Eligible listing to publish.');
}

const image = await jpegWithExif(browser);

const evidence = await uploadEvidence(seller, privateListing.resaleListingId, image.original);
const evidenceId = evidence.body?.itemIds?.[0] ?? null;

const evidenceDownload = evidenceId
  ? await fetch(
      `${API}/api/v1/marketplace/listings/${privateListing.resaleListingId}/evidence/${evidenceId}/file`,
      { headers: auth(seller) },
    )
  : null;
const evidenceBytes = evidenceDownload?.ok ? Buffer.from(await evidenceDownload.arrayBuffer()) : null;

const evidenceAnonymous = evidenceId
  ? await fetch(`${API}/api/v1/marketplace/listings/${privateListing.resaleListingId}/evidence/${evidenceId}/file`)
  : null;

// Private photo on a non-live listing: owner can see it, anonymous cannot. Reuse an existing
// photo so the check stays repeatable after the first run.
const privateOwnerBefore = await listPhotos(seller, privateListing.resaleListingId);
const privatePhoto = (privateOwnerBefore.body?.length ?? 0) > 0
  ? { status: 'existing', body: privateOwnerBefore.body[0] }
  : await uploadPhoto(seller, privateListing.resaleListingId, image.original, 'private-draft.jpg');
const privateOwnerList = await listPhotos(seller, privateListing.resaleListingId);
const privateAnonymousList = await listPhotos(null, privateListing.resaleListingId);
const privateOwnerFile = privatePhoto.body
  ? await fetchPhoto(seller, privateListing.resaleListingId, privatePhoto.body.listingPhotoId)
  : null;
const privateAnonymousFile = privatePhoto.body
  ? await fetchPhoto(null, privateListing.resaleListingId, privatePhoto.body.listingPhotoId)
  : null;

// Public photo: uploaded while Eligible, then the seller publishes the listing. On a repeat run an
// already-live listing with a visible photo is used instead.
let publicPhoto = { status: 'existing', body: publicPhotoSummary };
let publishResponse = { status: null };
let publishedBody = { statusCode: publicListing?.statusCode ?? null };

if (!publicListing) {
  const ownerList = await listPhotos(publicSeller, publishable.resaleListingId);
  publicPhoto = (ownerList.body?.length ?? 0) > 0
    ? { status: 'existing', body: ownerList.body[0] }
    : await uploadPhoto(publicSeller, publishable.resaleListingId, image.original, 'public-live.jpg');

  publishResponse = await fetch(
    `${API}/api/v1/marketplace/listings/${publishable.resaleListingId}/publish`,
    { method: 'POST', headers: auth(publicSeller) },
  );
  publishedBody = await publishResponse.json().catch(() => null);
  publicListing = { ...publishable, statusCode: publishedBody?.statusCode ?? publishable.statusCode };
}

const publicAnonymousList = await listPhotos(null, publicListing.resaleListingId);
const publicPhotoId = publicPhoto.body?.listingPhotoId ?? publicAnonymousList.body?.[0]?.listingPhotoId;
const publicAnonymousFile = publicPhotoId
  ? await fetchPhoto(null, publicListing.resaleListingId, publicPhotoId)
  : null;

const result = {
  generatedAt: new Date().toISOString(),
  accounts: {
    seller: 'layla.hassan@demo.techwise.dev',
    publicSeller: 'nour.adel@demo.techwise.dev',
  },
  evidence: {
    listingId: privateListing.resaleListingId,
    status: evidence.status,
    evidenceId,
    assessmentOutcome: evidence.body?.assessmentOutcome ?? null,
    originalSizeBytes: evidence.body?.originalSizeBytes ?? null,
    storedSizeBytes: evidence.body?.storedSizeBytes ?? null,
    uploadSizeBytes: image.original.length,
    downloadStatus: evidenceDownload?.status ?? null,
    downloadContentType: evidenceDownload?.headers.get('content-type') ?? null,
    downloadedSizeBytes: evidenceBytes?.length ?? null,
    downloadedIsJpeg: evidenceBytes ? evidenceBytes.subarray(0, 3).toString('hex') === 'ffd8ff' : false,
    exifProbe: image.probe,
    exifStillPresent: evidenceBytes ? evidenceBytes.includes(Buffer.from(image.probe)) : null,
    anonymousDownloadStatus: evidenceAnonymous?.status ?? null,
  },
  privatePhoto: {
    listingStatus: privateListing.statusCode,
    uploadStatus: privatePhoto.status,
    ownerVisibleCount: privateOwnerList.body?.length ?? null,
    anonymousVisibleCount: privateAnonymousList.body?.length ?? null,
    ownerFileStatus: privateOwnerFile?.status ?? null,
    ownerFileContentType: privateOwnerFile?.contentType ?? null,
    anonymousFileStatus: privateAnonymousFile?.status ?? null,
    anonymousFileBytes: privateAnonymousFile?.bytes?.length ?? 0,
  },
  publicPhoto: {
    listingId: publicListing.resaleListingId,
    intermediateStatus: publicListing.statusCode,
    uploadStatus: publicPhoto.status,
    uploadPixelWidth: publicPhoto.body?.pixelWidth ?? null,
    uploadPixelHeight: publicPhoto.body?.pixelHeight ?? null,
    uploadOriginalSize: publicPhoto.body?.originalSizeBytes ?? null,
    uploadStoredSize: publicPhoto.body?.sizeBytes ?? null,
    publishStatus: publishResponse.status,
    publishedStatus: publishedBody?.statusCode ?? null,
    anonymousVisibleCount: publicAnonymousList.body?.length ?? null,
    anonymousFileStatus: publicAnonymousFile?.status ?? null,
    anonymousFileContentType: publicAnonymousFile?.contentType ?? null,
    anonymousFileIsJpeg: publicAnonymousFile?.bytes
      ? publicAnonymousFile.bytes.subarray(0, 3).toString('hex') === 'ffd8ff'
      : false,
    anonymousFileExifPresent: publicAnonymousFile?.bytes
      ? publicAnonymousFile.bytes.includes(Buffer.from(image.probe))
      : null,
  },
  photoIds: {
    private: privatePhoto.body?.listingPhotoId ?? null,
    public: publicPhoto.body?.listingPhotoId ?? null,
  },
  ui: {},
  consoleErrors: errors,
};

// Sell workspace: the manager shows the stored copy and both sizes.
const sellerContext = await browser.newContext({ viewport: { width: 1440, height: 1500 } });
await sellerContext.addInitScript(
  ([key, value]) => window.sessionStorage.setItem(key, value),
  ['techwise.session', JSON.stringify(seller)],
);
const sellPage = await sellerContext.newPage();
sellPage.on('pageerror', (error) => errors.push('pageerror: ' + error.message));
sellPage.on('console', (message) => {
  if (message.type() === 'error') errors.push('console: ' + message.text());
});

await sellPage.goto(`${APP}/sell/manage`, { waitUntil: 'networkidle' });
const ownerPhotoCount = privateOwnerList.body?.length ?? 0;
await sellPage
  .getByText(`Public photos · ${ownerPhotoCount}/4`, { exact: false })
  .first()
  .waitFor({ timeout: 30_000 });

result.ui.sell = await sellPage.evaluate((count) => {
  const text = document.body.innerText;
  return {
    hasPrivatePhotoBadge: text.includes(`Public photos · ${count}/4`),
    hasReencodeNote: text.includes('EXIF/GPS metadata'),
    hasSizeArrow: text.includes('→'),
    hasDatabaseCopyNote: text.includes('stored as'),
    hasNoOverflow: document.documentElement.scrollWidth <= window.innerWidth + 1,
  };
}, ownerPhotoCount);
await sellPage.screenshot({ path: `${out}/package-f-evidence-photos-1440.png`, fullPage: true });

// Public listing page: the seller photo is visible to a signed-out visitor.
const publicContext = await browser.newContext({ viewport: { width: 1440, height: 1400 } });
const publicPage = await publicContext.newPage();
publicPage.on('pageerror', (error) => errors.push('pageerror: ' + error.message));
publicPage.on('console', (message) => {
  if (message.type() === 'error') errors.push('console: ' + message.text());
});

await publicPage.goto(`${APP}/market/${publicListing.resaleListingId}`, { waitUntil: 'networkidle' });
await publicPage.getByText('Selected by the seller', { exact: false }).first().waitFor({ timeout: 30_000 });

result.ui.public = await publicPage.evaluate(() => {
  const text = document.body.innerText;
  const sellerImages = [...document.querySelectorAll('img')].filter((image) =>
    (image.alt ?? '').startsWith('Seller photo'),
  );

  return {
    hasSellerPhotosHeading: text.includes('Selected by the seller'),
    sellerImageCount: sellerImages.length,
    firstImageVisible: sellerImages[0]
      ? sellerImages[0].getBoundingClientRect().width > 0 && sellerImages[0].naturalWidth > 0
      : false,
    hasNoOverflow: document.documentElement.scrollWidth <= window.innerWidth + 1,
  };
});
await publicPage.screenshot({ path: `${out}/package-f-public-photo-1440.png`, fullPage: true });

await publicPage.setViewportSize({ width: 390, height: 1200 });
await publicPage.waitForTimeout(400);
result.ui.publicMobile = await publicPage.evaluate(() => ({
  overflowX: document.documentElement.scrollWidth > window.innerWidth + 1,
  hasSellerPhotosHeading: document.body.innerText.includes('Selected by the seller'),
}));
await publicPage.screenshot({ path: `${out}/package-f-public-photo-390.png`, fullPage: true });

await browser.close();

await writeFile(`${out}/package-f-storage.json`, JSON.stringify(result, null, 2));
console.log(JSON.stringify(result, null, 2));

const failures = [];
if (result.evidence.status !== 201) failures.push('evidence upload did not return 201');
if (!result.evidence.evidenceId) failures.push('missing evidence id');
if (result.evidence.downloadStatus !== 200) failures.push('evidence download');
if (!result.evidence.downloadedIsJpeg) failures.push('stored evidence is not JPEG');
if (result.evidence.exifStillPresent !== false) failures.push('EXIF probe survived re-encoding');
if (!(result.evidence.originalSizeBytes >= result.evidence.uploadSizeBytes)) {
  failures.push('original size was not recorded');
}
if (!(result.evidence.storedSizeBytes > 0)) failures.push('stored size missing');
if (result.evidence.anonymousDownloadStatus !== 401 && result.evidence.anonymousDownloadStatus !== 403) {
  failures.push('anonymous evidence download was not denied');
}
if (!['existing', 201].includes(result.privatePhoto.uploadStatus)) failures.push('private photo upload');
if (result.privatePhoto.ownerVisibleCount !== ownerPhotoCount) failures.push('owner cannot see draft photo');
if (result.privatePhoto.anonymousVisibleCount !== 0) failures.push('draft photo leaked to anonymous list');
if (result.privatePhoto.ownerFileStatus !== 200) failures.push('owner cannot read draft photo bytes');
if (result.privatePhoto.anonymousFileStatus !== 404) failures.push('draft photo bytes leaked anonymously');
if (!['existing', 201].includes(result.publicPhoto.uploadStatus)) failures.push('public photo upload');
if (result.publicPhoto.publishStatus !== null && result.publicPhoto.publishStatus !== 200) {
  failures.push('publish');
}
if (result.publicPhoto.publishedStatus !== 'Active') failures.push('listing did not become Active');
if (result.publicPhoto.anonymousVisibleCount !== 1) failures.push('live photo not visible anonymously');
if (result.publicPhoto.anonymousFileStatus !== 200) failures.push('live photo bytes not public');
if (result.publicPhoto.anonymousFileExifPresent !== false) failures.push('public photo still carries EXIF');
if (!result.ui.sell.hasPrivatePhotoBadge) failures.push('sell page photo badge');
if (!result.ui.sell.hasReencodeNote) failures.push('sell page re-encode note');
if (!result.ui.sell.hasSizeArrow) failures.push('sell page size comparison');
if (!result.ui.sell.hasDatabaseCopyNote) failures.push('sell page database copy copy');
if (!result.ui.sell.hasNoOverflow) failures.push('sell page overflow');
if (!result.ui.public.hasSellerPhotosHeading) failures.push('public seller photos heading');
if (result.ui.public.sellerImageCount < 1) failures.push('public seller image');
if (!result.ui.public.firstImageVisible) failures.push('public seller image not rendered');
if (!result.ui.public.hasNoOverflow) failures.push('public page overflow');
if (result.ui.publicMobile.overflowX) failures.push('public mobile overflow');
if (errors.length > 0) failures.push('console errors');

if (failures.length > 0) {
  console.error('FAILED:', failures.join(' | '));
  process.exitCode = 1;
} else {
  console.log('PASS package F');
}
