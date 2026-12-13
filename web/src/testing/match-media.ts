/** Controle de um `matchMedia` falso: o jsdom não implementa a API. */
export interface MatchMediaController {
  /** Muda a preferência por tema escuro e avisa quem está ouvindo. */
  setDark(dark: boolean): void;
  /** Quantos ouvintes de "change" estão ligados agora. */
  listenerCount(): number;
}

/**
 * Instala um `window.matchMedia` que só entende "(prefers-color-scheme: dark)".
 * Lembrar de chamar `restore()` do retorno não é preciso: cada teste instala o seu.
 */
export function installMatchMedia(initialDark: boolean): MatchMediaController {
  let dark = initialDark;
  const listeners = new Set<(event: MediaQueryListEvent) => void>();

  window.matchMedia = (query: string): MediaQueryList => {
    const isDarkQuery = query.includes('prefers-color-scheme: dark');
    return {
      get matches() {
        return isDarkQuery && dark;
      },
      media: query,
      addEventListener: (_type: string, listener: (event: MediaQueryListEvent) => void) => {
        listeners.add(listener);
      },
      removeEventListener: (_type: string, listener: (event: MediaQueryListEvent) => void) => {
        listeners.delete(listener);
      },
    } as unknown as MediaQueryList;
  };

  return {
    setDark(value: boolean): void {
      dark = value;
      for (const listener of listeners) {
        listener({ matches: value } as MediaQueryListEvent);
      }
    },
    listenerCount: () => listeners.size,
  };
}
