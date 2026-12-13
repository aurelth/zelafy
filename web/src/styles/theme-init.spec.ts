import { jest } from '@jest/globals';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { TestBed } from '@angular/core/testing';
import { THEME_STORAGE_KEY, ThemeStore } from '../app/core/theme/theme.store';
import { blockStorage } from '../testing/blocked-storage';
import { installMatchMedia } from '../testing/match-media';

const script = readFileSync(resolve(process.cwd(), 'public/theme-init.js'), 'utf-8');

/** Roda public/theme-init.js como o navegador roda, antes do Angular. */
function runThemeInit(): string | null {
  document.documentElement.removeAttribute('data-theme');
  const element = document.createElement('script');
  element.textContent = script;
  document.head.append(element);
  element.remove();
  return document.documentElement.getAttribute('data-theme');
}

describe('theme-init.js', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    jest.restoreAllMocks();
  });

  const cases: { stored: string | null; systemDark: boolean; expected: 'light' | 'dark' }[] = [
    { stored: null, systemDark: false, expected: 'light' },
    { stored: null, systemDark: true, expected: 'dark' },
    { stored: 'system', systemDark: true, expected: 'dark' },
    { stored: 'light', systemDark: true, expected: 'light' },
    { stored: 'dark', systemDark: false, expected: 'dark' },
    { stored: 'purple', systemDark: true, expected: 'dark' },
  ];

  it.each(cases)(
    'chooses $expected when stored is $stored and the system is dark: $systemDark',
    ({ stored, systemDark, expected }) => {
      installMatchMedia(systemDark);
      if (stored !== null) localStorage.setItem(THEME_STORAGE_KEY, stored);

      expect(runThemeInit()).toBe(expected);
    },
  );

  it.each(cases)(
    'agrees with the ThemeStore for stored=$stored, system dark=$systemDark',
    ({ stored, systemDark }) => {
      installMatchMedia(systemDark);
      if (stored !== null) localStorage.setItem(THEME_STORAGE_KEY, stored);
      const early = runThemeInit();

      document.documentElement.removeAttribute('data-theme');
      TestBed.inject(ThemeStore);
      TestBed.tick();

      expect(document.documentElement.getAttribute('data-theme')).toBe(early);
    },
  );

  it('does not break when the storage is blocked', () => {
    installMatchMedia(true);
    blockStorage('read');

    expect(runThemeInit()).toBe('dark');
  });
});
