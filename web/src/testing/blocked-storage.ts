import { jest } from '@jest/globals';

/**
 * Faz o `localStorage` falhar como num navegador com o armazenamento bloqueado
 * (modo privado, bloqueio de cookies, cota cheia). Os mocks saem com
 * `jest.restoreAllMocks()` no `afterEach` do teste.
 */
export function blockStorage(access: 'read' | 'write' | 'both' = 'both'): void {
  if (access !== 'write') {
    jest.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new DOMException('blocked', 'SecurityError');
    });
  }
  if (access !== 'read') {
    jest.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('blocked', 'SecurityError');
    });
  }
}
