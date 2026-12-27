import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CATALOG } from '../../../testing/catalog-fakes';
import { CATALOG_ROUTE, CatalogStore } from './catalog.store';

describe('CatalogStore', () => {
  let store: CatalogStore;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    store = TestBed.inject(CatalogStore);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  const fail = (): void => {
    http.expectOne(CATALOG_ROUTE).error(new ProgressEvent('error'));
  };

  it('asks for nothing until a page needs it', () => {
    expect(store.ready()).toBe(false);
    expect(store.failed()).toBe(false);
    expect(store.categories()).toEqual([]);
    expect(store.cities()).toEqual([]);
  });

  it('reads the public catalog and says it is ready', async () => {
    const loaded = store.load();
    const request = http.expectOne('/api/marketplace/catalog');
    expect(request.request.method).toBe('GET');
    request.flush(CATALOG);

    await expect(loaded).resolves.toBe(true);
    expect(store.ready()).toBe(true);
    expect(store.categories()).toEqual(CATALOG.categories);
    expect(store.cities()).toEqual(CATALOG.cities);
  });

  it('makes one request when two pages ask at the same time', async () => {
    const loads = Promise.all([store.load(), store.load()]);
    http.expectOne(CATALOG_ROUTE).flush(CATALOG);

    await expect(loads).resolves.toEqual([true, true]);
  });

  it('says it failed, without throwing, and works when tried again', async () => {
    const first = store.load();
    fail();
    await expect(first).resolves.toBe(false);
    expect(store.failed()).toBe(true);

    const second = store.load();
    expect(store.failed()).toBe(false);
    http.expectOne(CATALOG_ROUTE).flush(CATALOG);
    await expect(second).resolves.toBe(true);
  });

  it('reads again on the next page, showing what it has meanwhile, and takes what changed', async () => {
    const first = store.load();
    http.expectOne(CATALOG_ROUTE).flush(CATALOG);
    await first;

    const second = store.load();
    expect(store.ready()).toBe(true);
    http.expectOne(CATALOG_ROUTE).flush({ ...CATALOG, categories: CATALOG.categories.slice(1) });
    await second;

    expect(store.categories()[0].name).toBe('Reparos gerais');
  });

  it('keeps what it had when a later read fails', async () => {
    const first = store.load();
    http.expectOne(CATALOG_ROUTE).flush(CATALOG);
    await first;

    const second = store.load();
    fail();

    await expect(second).resolves.toBe(true);
    expect(store.failed()).toBe(false);
    expect(store.categories()).toEqual(CATALOG.categories);
  });
});
