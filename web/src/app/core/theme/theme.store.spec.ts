import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { blockStorage } from '../../../testing/blocked-storage';
import { installMatchMedia, MatchMediaController } from '../../../testing/match-media';
import { THEME_STORAGE_KEY, ThemeStore } from './theme.store';

describe('ThemeStore', () => {
  let media: MatchMediaController;

  const create = (): InstanceType<typeof ThemeStore> => {
    const store = TestBed.inject(ThemeStore);
    TestBed.tick();
    return store;
  };
  const htmlTheme = (): string | null => document.documentElement.getAttribute('data-theme');

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    media = installMatchMedia(false);
  });

  afterEach(() => {
    jest.restoreAllMocks();
  });

  it('follows the system by default: light', () => {
    const store = create();

    expect(store.mode()).toBe('system');
    expect(store.theme()).toBe('light');
    expect(htmlTheme()).toBe('light');
  });

  it('follows the system by default: dark', () => {
    media.setDark(true);

    const store = create();

    expect(store.theme()).toBe('dark');
    expect(htmlTheme()).toBe('dark');
  });

  it('follows the system when it changes while in system mode', () => {
    const store = create();

    media.setDark(true);
    TestBed.tick();

    expect(store.theme()).toBe('dark');
    expect(htmlTheme()).toBe('dark');

    media.setDark(false);
    TestBed.tick();

    expect(htmlTheme()).toBe('light');
  });

  it('ignores system changes once a theme is chosen', () => {
    const store = create();
    store.setMode('light');

    media.setDark(true);
    TestBed.tick();

    expect(store.theme()).toBe('light');
    expect(htmlTheme()).toBe('light');
  });

  it('applies and stores a chosen theme', () => {
    const store = create();

    store.setMode('dark');
    TestBed.tick();

    expect(store.theme()).toBe('dark');
    expect(htmlTheme()).toBe('dark');
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');
  });

  it('goes back to following the system', () => {
    media.setDark(true);
    const store = create();
    store.setMode('light');
    TestBed.tick();

    store.setMode('system');
    TestBed.tick();

    expect(store.theme()).toBe('dark');
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('system');
  });

  it('restores the stored choice on start', () => {
    localStorage.setItem(THEME_STORAGE_KEY, 'dark');

    const store = create();

    expect(store.mode()).toBe('dark');
    expect(htmlTheme()).toBe('dark');
  });

  it('ignores a stored value it does not know', () => {
    localStorage.setItem(THEME_STORAGE_KEY, 'purple');

    const store = create();

    expect(store.mode()).toBe('system');
  });

  it('works without any storage', () => {
    blockStorage();

    const store = create();

    expect(() => {
      store.setMode('dark');
    }).not.toThrow();
    TestBed.tick();
    expect(htmlTheme()).toBe('dark');
  });

  it('stops listening to the system when destroyed', () => {
    create();
    expect(media.listenerCount()).toBe(1);

    TestBed.resetTestingModule();

    expect(media.listenerCount()).toBe(0);
  });
});
