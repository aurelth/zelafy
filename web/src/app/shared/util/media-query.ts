import { DestroyRef, Signal, inject, signal } from '@angular/core';

/** O tamanho a partir do qual o Tailwind troca o celular pelo computador (`md:`). */
export const WIDE_QUERY = '(min-width: 768px)';

/**
 * Um sinal que diz se a consulta de mídia vale agora e acompanha as mudanças (girar o aparelho, redimensionar a
 * janela). Só dentro de um contexto de injeção: o ouvinte sai junto com o componente. Sem `matchMedia` (testes,
 * navegador antigo) vale falso.
 */
export function mediaQuery(query: string): Signal<boolean> {
  const list = typeof window.matchMedia === 'function' ? window.matchMedia(query) : null;
  const matches = signal(list?.matches ?? false);
  if (list !== null) {
    const listener = (event: MediaQueryListEvent): void => {
      matches.set(event.matches);
    };
    list.addEventListener('change', listener);
    inject(DestroyRef).onDestroy(() => {
      list.removeEventListener('change', listener);
    });
  }
  return matches.asReadonly();
}
