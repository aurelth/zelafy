import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { USER, deferred } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore } from '../../../testing/auth-store-fake';
import { fakeObjectUrls } from '../../../testing/object-urls';
import { CurrentUser } from './auth.models';
import { OwnPhoto } from './own-photo';
import { ProfilePhotoApi } from './profile-photo.api';

const withPhoto = (photoId: string | null): CurrentUser => ({ ...USER, photoId });
const PHOTO = new Blob(['x'], { type: 'image/jpeg' });

describe('OwnPhoto', () => {
  let auth: AuthStoreFake;
  let get: jest.Mock<ProfilePhotoApi['get']>;
  let own: OwnPhoto;
  let open: Set<string>;

  const settle = async (): Promise<void> => {
    TestBed.tick();
    await new Promise((resolve) => setTimeout(resolve, 0));
  };
  const start = async (user: CurrentUser | null): Promise<void> => {
    auth = fakeAuthStore('authenticated', user);
    TestBed.configureTestingModule({
      providers: [auth.provider, { provide: ProfilePhotoApi, useValue: { get } }],
    });
    own = TestBed.inject(OwnPhoto);
    await settle();
  };

  beforeEach(() => {
    open = fakeObjectUrls().open;
    get = jest.fn<ProfilePhotoApi['get']>().mockResolvedValue(PHOTO);
  });

  it('asks for nothing while there is no person or no photo', async () => {
    await start(null);
    auth.user.set(withPhoto(null));
    await settle();

    expect(get).not.toHaveBeenCalled();
    expect(own.url()).toBeNull();
  });

  it('reads the photo once, and again only when it changes, letting the old one go', async () => {
    await start(withPhoto('p1'));
    expect(own.url()).toBe('blob:1');

    auth.user.set({ ...withPhoto('p1'), name: 'Outro Nome' });
    await settle();
    expect(get).toHaveBeenCalledTimes(1);

    auth.user.set(withPhoto('p2'));
    await settle();
    expect(get).toHaveBeenCalledTimes(2);
    expect(own.url()).toBe('blob:2');
    expect([...open]).toEqual(['blob:2']);
  });

  it('forgets the photo when it is removed and when the person leaves', async () => {
    await start(withPhoto('p1'));

    auth.user.set(null);
    await settle();

    expect(own.url()).toBeNull();
    expect(open.size).toBe(0);
  });

  it('shows the initials when the photo does not come', async () => {
    get.mockRejectedValue(new Error('sem rede'));

    await start(withPhoto('p1'));

    expect(own.url()).toBeNull();
  });

  it('never shows the photo of who already left', async () => {
    const slow = deferred<Blob>();
    get.mockReturnValue(slow.promise);
    await start(withPhoto('p1'));
    auth.user.set(null);
    await settle();

    slow.resolve(PHOTO);
    await settle();

    expect(own.url()).toBeNull();
    expect(open.size).toBe(0);
  });

  it('shows the photo just saved at once, without reading it back', async () => {
    await start(withPhoto('p1'));

    own.use('p2', PHOTO);
    auth.user.set(withPhoto('p2'));
    await settle();

    expect(own.url()).toBe('blob:2');
    expect(get).toHaveBeenCalledTimes(1);
    expect([...open]).toEqual(['blob:2']);
  });
});
