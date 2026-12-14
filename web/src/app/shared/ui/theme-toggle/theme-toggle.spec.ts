import { jest } from '@jest/globals';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { blockStorage } from '../../../../testing/blocked-storage';
import { installMatchMedia, MatchMediaController } from '../../../../testing/match-media';
import { THEME_STORAGE_KEY, ThemeStore } from '../../../core/theme/theme.store';
import { ThemeToggle } from './theme-toggle';

const MOON = 'M20.2 14.6A8.6 8.6 0 0 1 9.4 3.8a8.6 8.6 0 1 0 10.8 10.8z';
const SUN_CIRCLE = 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8z';

describe('ThemeToggle', () => {
  let media: MatchMediaController;

  const render = async (): Promise<{
    fixture: ComponentFixture<ThemeToggle>;
    root: HTMLElement;
    button: HTMLButtonElement;
  }> => {
    const fixture = TestBed.createComponent(ThemeToggle);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    return { fixture, root, button: root.querySelector('button')! };
  };
  /** Aperta o botão e espera o efeito do tema e a tela se acertarem. */
  const press = async (fixture: ComponentFixture<ThemeToggle>, button: HTMLButtonElement) => {
    button.click();
    TestBed.tick();
    await fixture.whenStable();
  };
  const paths = (root: HTMLElement): (string | null)[] =>
    [...root.querySelectorAll('path')].map((path) => path.getAttribute('d'));
  const htmlTheme = (): string | null => document.documentElement.getAttribute('data-theme');

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    media = installMatchMedia(false);
  });

  afterEach(() => {
    jest.restoreAllMocks();
  });

  it('shows the moon in the light theme, and says the tap goes to the dark one', async () => {
    const { root, button } = await render();

    expect(paths(root)).toEqual([MOON]);
    expect(button.getAttribute('aria-label')).toBe('Mudar para o tema escuro');
    expect(button.getAttribute('title')).toBe('Mudar para o tema escuro');
  });

  it('shows the sun in the dark theme, and says the tap goes to the light one', async () => {
    media.setDark(true);

    const { root, button } = await render();

    expect(paths(root)[0]).toBe(SUN_CIRCLE);
    expect(paths(root)).toHaveLength(9);
    expect(button.getAttribute('aria-label')).toBe('Mudar para o tema claro');
    expect(button.getAttribute('title')).toBe('Mudar para o tema claro');
  });

  it('is a plain button that never submits a form and is not a toggle button for screen readers', async () => {
    const { button } = await render();

    expect(button.getAttribute('type')).toBe('button');
    expect(button.hasAttribute('aria-pressed')).toBe(false);
  });

  it('is the 46 px square of the prototype, with the moon in the text color and the sun in the accent', async () => {
    const light = await render();

    expect(light.button.getAttribute('data-variant')).toBe('square');
    expect(light.button.classList.contains('text-ink')).toBe(true);
    expect(light.button.classList.contains('text-accent')).toBe(false);

    TestBed.inject(ThemeStore).setMode('dark');
    TestBed.tick();
    await light.fixture.whenStable();

    expect(light.button.classList.contains('text-accent')).toBe(true);
    expect(light.button.classList.contains('text-ink')).toBe(false);
  });

  it('keeps the states of the prototype sheet: soft background on hover and press, a little smaller when pressed, 12 px corners on the web', async () => {
    const { button } = await render();

    for (const name of [
      'hover:bg-surface-soft',
      'active:bg-surface-soft',
      'active:scale-[0.96]',
      'md:rounded-xl',
    ]) {
      expect(button.classList.contains(name)).toBe(true);
    }
  });

  it('goes to the dark theme when pressed in the light one, and remembers the choice', async () => {
    const { fixture, root, button } = await render();

    await press(fixture, button);

    expect(TestBed.inject(ThemeStore).mode()).toBe('dark');
    expect(htmlTheme()).toBe('dark');
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');
    expect(button.getAttribute('aria-label')).toBe('Mudar para o tema claro');
    expect(paths(root)[0]).toBe(SUN_CIRCLE);
  });

  it('goes back to the light theme when pressed again', async () => {
    const { fixture, root, button } = await render();

    await press(fixture, button);
    await press(fixture, button);

    expect(TestBed.inject(ThemeStore).mode()).toBe('light');
    expect(htmlTheme()).toBe('light');
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('light');
    expect(button.getAttribute('aria-label')).toBe('Mudar para o tema escuro');
    expect(paths(root)).toEqual([MOON]);
  });

  it('leaves the device preference when the device is dark and the person asks for the light theme', async () => {
    media.setDark(true);
    const { fixture, button } = await render();

    await press(fixture, button);

    expect(TestBed.inject(ThemeStore).mode()).toBe('light');
    expect(htmlTheme()).toBe('light');

    media.setDark(true);
    TestBed.tick();

    expect(htmlTheme()).toBe('light');
  });

  it('still switches the theme when the browser blocks the storage', async () => {
    blockStorage();
    const { fixture, button } = await render();

    await press(fixture, button);

    expect(htmlTheme()).toBe('dark');
    expect(button.getAttribute('aria-label')).toBe('Mudar para o tema claro');
  });

  it('starts with the choice the person made before', async () => {
    localStorage.setItem(THEME_STORAGE_KEY, 'dark');

    const { button } = await render();

    expect(button.getAttribute('aria-label')).toBe('Mudar para o tema claro');
  });
});
