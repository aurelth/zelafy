import { existsSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const root = process.cwd();
const read = (path: string): string => readFileSync(resolve(root, path), 'utf-8');

interface ManifestIcon {
  src: string;
  sizes: string;
  type: string;
  purpose: string;
}
interface Manifest {
  name: string;
  short_name: string;
  lang: string;
  start_url: string;
  scope: string;
  display: string;
  theme_color: string;
  background_color: string;
  icons: ManifestIcon[];
}

const manifest = JSON.parse(read('public/manifest.webmanifest')) as Manifest;

/** Largura e altura de um PNG, lidas do cabeçalho IHDR. */
function pngSize(path: string): string {
  const bytes = readFileSync(resolve(root, path));
  return `${bytes.readUInt32BE(16)}x${bytes.readUInt32BE(20)}`;
}

describe('PWA', () => {
  it('has what Chrome needs to offer the install', () => {
    expect(manifest.name).toBe('Zelafy');
    expect(manifest.short_name).toBe('Zelafy');
    expect(manifest.lang).toBe('pt-BR');
    expect(manifest.start_url).toBe('/');
    expect(manifest.scope).toBe('/');
    expect(manifest.display).toBe('standalone');
  });

  it('declares 192 and 512 icons, and a maskable one', () => {
    const anySizes = manifest.icons.filter((i) => i.purpose === 'any').map((i) => i.sizes);

    expect(anySizes).toEqual(expect.arrayContaining(['192x192', '512x512']));
    expect(manifest.icons.some((i) => i.purpose === 'maskable')).toBe(true);
  });

  it.each(manifest.icons)('icon $src exists and has the size it declares', (icon) => {
    const path = `public/${icon.src}`;

    expect(existsSync(resolve(root, path))).toBe(true);
    expect(pngSize(path)).toBe(icon.sizes);
  });

  it('has the Apple touch icon (180x180) and the favicons', () => {
    expect(pngSize('public/icons/apple-touch-icon.png')).toBe('180x180');
    expect(existsSync(resolve(root, 'public/favicon.svg'))).toBe(true);
    expect(existsSync(resolve(root, 'public/favicon.ico'))).toBe(true);
  });

  it('links the manifest, the icons and the theme script from index.html', () => {
    const html = read('src/index.html');

    expect(html).toContain('<html lang="pt-BR">');
    expect(html).toContain('rel="manifest" href="manifest.webmanifest"');
    expect(html).toContain('rel="apple-touch-icon" href="icons/apple-touch-icon.png"');
    expect(html).toContain('<script src="theme-init.js"></script>');
  });

  it('never lets the service worker handle the API', () => {
    const config = JSON.parse(read('ngsw-config.json')) as {
      navigationUrls: string[];
      dataGroups?: unknown[];
    };

    expect(config.navigationUrls).toContain('!/api/**');
    expect(config.dataGroups ?? []).toHaveLength(0);
  });
});
