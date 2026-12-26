import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { USER } from '../../../testing/auth-fakes';
import { ProfilePhotoApi } from './profile-photo.api';

const ROUTE = '/api/profile/photo';

describe('ProfilePhotoApi', () => {
  let api: ProfilePhotoApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(ProfilePhotoApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('reads the photo as bytes', async () => {
    const photo = new Blob(['x'], { type: 'image/jpeg' });
    const read = api.get();

    const request = http.expectOne(ROUTE);
    expect(request.request.method).toBe('GET');
    expect(request.request.responseType).toBe('blob');
    request.flush(photo);

    await expect(read).resolves.toBe(photo);
  });

  it('sends the photo as a form with the field "file", and returns the person as they are now', async () => {
    const saved = api.set(new Blob(['abc'], { type: 'image/jpeg' }));

    const request = http.expectOne(ROUTE);
    expect(request.request.method).toBe('PUT');
    const file = (request.request.body as FormData).get('file') as File;
    expect(file.size).toBe(3);
    expect(file.type).toBe('image/jpeg');
    expect(file.name).toBe('foto.jpg');
    request.flush({ ...USER, photoId: 'p1' });

    await expect(saved).resolves.toMatchObject({ photoId: 'p1' });
  });

  it('removes the photo with a DELETE', async () => {
    const removed = api.remove();

    const request = http.expectOne(ROUTE);
    expect(request.request.method).toBe('DELETE');
    request.flush(USER);

    await expect(removed).resolves.toEqual(USER);
  });
});
