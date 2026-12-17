/** Controle de um `matchMedia` falso: o jsdom não implementa a API. */
export interface MatchMediaController {
  /** Muda a preferência por tema escuro e avisa quem está ouvindo. */
  setDark(dark: boolean): void;
  /** Muda a largura da tela (verdadeiro: a partir de 768 px, o computador) e avisa quem está ouvindo. */
  setWide(wide: boolean): void;
  /** Quantos ouvintes de "change" estão ligados agora (de qualquer consulta). */
  listenerCount(): number;
}

type Listener = (event: MediaQueryListEvent) => void;

/**
 * Instala um `window.matchMedia` que só entende "(prefers-color-scheme: dark)" e "(min-width: 768px)" (a largura
 * do computador; começa estreita, como um celular). Lembrar de chamar `restore()` do retorno não é preciso: cada
 * teste instala o seu.
 */
export function installMatchMedia(initialDark: boolean, initialWide = false): MatchMediaController {
  let dark = initialDark;
  let wide = initialWide;
  const darkListeners = new Set<Listener>();
  const wideListeners = new Set<Listener>();

  window.matchMedia = (query: string): MediaQueryList => {
    const isDarkQuery = query.includes('prefers-color-scheme: dark');
    const isWideQuery = query.includes('min-width: 768px');
    const listeners = isWideQuery ? wideListeners : darkListeners;
    return {
      get matches() {
        return (isDarkQuery && dark) || (isWideQuery && wide);
      },
      media: query,
      addEventListener: (_type: string, listener: Listener) => {
        listeners.add(listener);
      },
      removeEventListener: (_type: string, listener: Listener) => {
        listeners.delete(listener);
      },
    } as unknown as MediaQueryList;
  };

  return {
    setDark(value: boolean): void {
      dark = value;
      for (const listener of darkListeners) {
        listener({ matches: value } as MediaQueryListEvent);
      }
    },
    setWide(value: boolean): void {
      wide = value;
      for (const listener of wideListeners) {
        listener({ matches: value } as MediaQueryListEvent);
      }
    },
    listenerCount: () => darkListeners.size + wideListeners.size,
  };
}
