import { DOCUMENT } from '@angular/common';
import { DestroyRef, computed, effect, inject } from '@angular/core';
import {
  patchState,
  signalStore,
  withComputed,
  withHooks,
  withMethods,
  withState,
} from '@ngrx/signals';
import { SafeStorage } from '../storage/safe-storage';

export type ThemeMode = 'light' | 'dark' | 'system';
export type Theme = 'light' | 'dark';

/** Mesma chave e mesma regra de public/theme-init.js, que roda antes do Angular. */
export const THEME_STORAGE_KEY = 'zelafy-theme';
const DARK_QUERY = '(prefers-color-scheme: dark)';

const isThemeMode = (value: string | null): value is ThemeMode =>
  value === 'light' || value === 'dark' || value === 'system';

interface ThemeState {
  /** O que a pessoa escolheu; "system" segue a preferência do aparelho. */
  mode: ThemeMode;
  systemDark: boolean;
}

export const ThemeStore = signalStore(
  { providedIn: 'root' },
  withState<ThemeState>({ mode: 'system', systemDark: false }),
  withComputed(({ mode, systemDark }) => ({
    /** O tema que de fato vale agora. */
    theme: computed<Theme>(() => {
      const chosen = mode();
      if (chosen === 'system') return systemDark() ? 'dark' : 'light';
      return chosen;
    }),
  })),
  withMethods((store, storage = inject(SafeStorage)) => ({
    setMode(mode: ThemeMode): void {
      patchState(store, { mode });
      storage.set(THEME_STORAGE_KEY, mode);
    },
  })),
  withHooks({
    onInit(store) {
      const doc = inject(DOCUMENT);
      const storage = inject(SafeStorage);
      const destroyRef = inject(DestroyRef);
      const query = doc.defaultView?.matchMedia(DARK_QUERY);

      const stored = storage.get(THEME_STORAGE_KEY);
      patchState(store, {
        mode: isThemeMode(stored) ? stored : 'system',
        systemDark: query?.matches ?? false,
      });

      if (query) {
        const onChange = (event: MediaQueryListEvent): void => {
          patchState(store, { systemDark: event.matches });
        };
        query.addEventListener('change', onChange);
        destroyRef.onDestroy(() => {
          query.removeEventListener('change', onChange);
        });
      }

      effect(() => {
        doc.documentElement.setAttribute('data-theme', store.theme());
      });
    },
  }),
);
