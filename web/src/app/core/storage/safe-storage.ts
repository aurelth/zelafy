import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';

/**
 * Acesso ao localStorage que nunca lança: em modo privado, com dados bloqueados ou em
 * visualizações isoladas o navegador pode recusar a leitura e a escrita. Quem usa isto
 * trata a falta de armazenamento como "sem valor guardado".
 */
@Injectable({ providedIn: 'root' })
export class SafeStorage {
  private readonly window = inject(DOCUMENT).defaultView;

  get(key: string): string | null {
    try {
      return this.window?.localStorage.getItem(key) ?? null;
    } catch {
      return null;
    }
  }

  set(key: string, value: string): void {
    try {
      this.window?.localStorage.setItem(key, value);
    } catch {
      // Sem armazenamento: a escolha vale só até fechar a página.
    }
  }

  remove(key: string): void {
    try {
      this.window?.localStorage.removeItem(key);
    } catch {
      // Sem armazenamento: não há o que apagar.
    }
  }
}
