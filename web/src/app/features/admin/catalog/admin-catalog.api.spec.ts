import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ADMIN_CATALOG } from '../../../../testing/catalog-fakes';
import { AdminCatalogApi } from './admin-catalog.api';
import { AdminCatalog, CategoryInput, ServiceInput } from './admin-catalog.models';

const CATEGORY: CategoryInput = { name: 'Jardinagem', description: 'Poda.', icon: 'leaf' };
const SERVICE: ServiceInput = { name: 'Poda', questions: [] };

type Call = (api: AdminCatalogApi) => Promise<AdminCatalog>;

describe('AdminCatalogApi', () => {
  let api: AdminCatalogApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(AdminCatalogApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it.each<[string, string, unknown, Call]>([
    ['GET', '', null, (a) => a.get()],
    ['POST', '/categories', CATEGORY, (a) => a.createCategory(CATEGORY)],
    ['PUT', '/categories/x', CATEGORY, (a) => a.updateCategory('x', CATEGORY)],
    ['PUT', '/categories/x/position', { position: 2 }, (a) => a.moveCategory('x', 2)],
    ['PUT', '/categories/x/active', { active: false }, (a) => a.setCategoryActive('x', false)],
    ['POST', '/categories/x/services', SERVICE, (a) => a.createService('x', SERVICE)],
    ['PUT', '/services/y', SERVICE, (a) => a.updateService('y', SERVICE)],
    ['PUT', '/services/y/active', { active: true }, (a) => a.setServiceActive('y', true)],
    ['PUT', '/questions', { questions: [] }, (a) => a.saveCommonQuestions([])],
    ['POST', '/cities', { ibgeCode: 4218202 }, (a) => a.addCity(4218202)],
    ['PUT', '/cities/z/active', { active: false }, (a) => a.setCityActive('z', false)],
  ])('%s /api/admin/catalog%s gives the catalog as it is now', async (method, path, body, call) => {
    const result = call(api);

    const sent = http.expectOne(`/api/admin/catalog${path}`);
    expect(sent.request.method).toBe(method);
    expect(sent.request.body).toEqual(body);
    sent.flush(ADMIN_CATALOG);
    await expect(result).resolves.toEqual(ADMIN_CATALOG);
  });

  it('searches the official list of cities with ?search=', async () => {
    const result = api.searchMunicipalities('são b');

    const request = http.expectOne((req) => req.url === '/api/admin/catalog/municipalities');
    expect(request.request.params.get('search')).toBe('são b');
    request.flush([{ ibgeCode: 1, name: 'São Bento', state: 'SC' }]);
    await expect(result).resolves.toHaveLength(1);
  });
});
