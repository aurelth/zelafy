import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { networkFailure } from '../../../../testing/auth-fakes';
import { ADMIN_CATALOG } from '../../../../testing/catalog-fakes';
import { AdminCatalogApi } from './admin-catalog.api';
import { AdminCatalogStore } from './admin-catalog.store';

describe('AdminCatalogStore', () => {
  let get: jest.Mock<AdminCatalogApi['get']>;
  let store: AdminCatalogStore;

  beforeEach(() => {
    get = jest.fn<AdminCatalogApi['get']>().mockResolvedValue(ADMIN_CATALOG);
    TestBed.configureTestingModule({
      providers: [{ provide: AdminCatalogApi, useValue: { get } }],
    });
    store = TestBed.inject(AdminCatalogStore);
  });

  it('starts waiting and settles with the catalog', async () => {
    expect([store.phase(), store.settled()]).toEqual(['loading', false]);

    await store.load();

    expect([store.phase(), store.settled()]).toEqual(['ready', true]);
    expect(store.catalog()).toEqual(ADMIN_CATALOG);
  });

  it('settles as failed when nothing came, and waits again when tried again', async () => {
    get.mockRejectedValueOnce(networkFailure());
    await store.load();
    expect([store.phase(), store.settled()]).toEqual(['failed', true]);

    const again = store.load();
    expect(store.phase()).toBe('loading');
    await again;
    expect(store.phase()).toBe('ready');
  });

  it('keeps the catalog it has when a later read fails', async () => {
    await store.load();
    get.mockRejectedValueOnce(networkFailure());

    await store.load();

    expect(store.phase()).toBe('ready');
    expect(store.catalog()).toEqual(ADMIN_CATALOG);
  });
});
