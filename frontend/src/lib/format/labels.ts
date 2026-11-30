/**
 * Human-readable labels for backend vocabulary codes.
 *
 * The API returns stable codes such as `InCustody`, `VeryGood`, `battery_cycles` or
 * `RetailerListingReference`. Customer-facing surfaces should never print those raw codes; this
 * helper converts them to sentence case without inventing a different vocabulary.
 */
export function readableLabel(code: string | null | undefined): string {
  if (!code) {
    return '';
  }

  const spaced = code
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/[_-]+/g, ' ')
    .replace(/\s+/g, ' ')
    .trim()
    .toLowerCase();

  const acronyms: Record<string, string> = {
    db: 'dB',
    gb: 'GB',
    gpu: 'GPU',
    hdd: 'HDD',
    hz: 'Hz',
    ram: 'RAM',
    ssd: 'SSD',
    uhd: 'UHD',
  };

  const words = spaced.split(' ').map((word) => acronyms[word] ?? word);
  if (!acronyms[spaced.split(' ')[0]]) {
    words[0] = words[0].charAt(0).toUpperCase() + words[0].slice(1);
  }
  return words.join(' ');
}

/** `1 product` / `3 products` — avoids the sloppy "product(s)" pattern in customer copy. */
export function plural(count: number, singular: string, pluralForm = `${singular}s`): string {
  return `${count} ${count === 1 ? singular : pluralForm}`;
}
