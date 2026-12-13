import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { blockStorage } from '../../../testing/blocked-storage';
import { SafeStorage } from './safe-storage';

describe('SafeStorage', () => {
  let storage: SafeStorage;

  beforeEach(() => {
    localStorage.clear();
    storage = TestBed.inject(SafeStorage);
  });

  afterEach(() => {
    jest.restoreAllMocks();
  });

  it('returns what was stored', () => {
    storage.set('k', 'v');

    expect(storage.get('k')).toBe('v');
    expect(localStorage.getItem('k')).toBe('v');
  });

  it('returns null for a key that was never stored', () => {
    expect(storage.get('missing')).toBeNull();
  });

  it('returns null when reading throws', () => {
    blockStorage('read');

    expect(storage.get('k')).toBeNull();
  });

  it('does not throw when writing fails', () => {
    blockStorage('write');

    expect(() => {
      storage.set('k', 'v');
    }).not.toThrow();
  });
});
