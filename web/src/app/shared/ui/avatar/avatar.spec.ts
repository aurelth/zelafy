import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { USER } from '../../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../../testing/auth-store-fake';
import { OwnPhoto } from '../../../core/auth/own-photo';
import { Avatar, OwnAvatar } from './avatar';

@Component({
  imports: [Avatar],
  template: `<zf-avatar [photo]="photo" [name]="name" [fallback]="fallback" />`,
})
class Host {
  photo: string | null = null;
  name: string | null = 'Marina Souza';
  fallback = '';
}

describe('Avatar', () => {
  const render = async (values: Partial<Host>): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Host);
    Object.assign(fixture.componentInstance, values);
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).querySelector('zf-avatar')!;
  };

  it('shows the photo in the place of the initials', async () => {
    const avatar = await render({ photo: 'blob:1' });

    const image = avatar.querySelector('img')!;
    expect(image.getAttribute('src')).toBe('blob:1');
    expect(image.alt).toBe('');
    expect(image.className).toContain('object-cover');
    expect(textOf(avatar)).toBe('');
    expect(avatar.getAttribute('aria-hidden')).toBe('true');
  });

  it('shows the initials without a photo, then the fallback, then the icon', async () => {
    expect(textOf(await render({ fallback: 'AD' }))).toBe('MS');
    expect(textOf(await render({ name: null, fallback: 'AD' }))).toBe('AD');
    const nobody = await render({ name: null });
    expect(textOf(nobody)).toBe('');
    expect(nobody.querySelector('zf-icon')).not.toBeNull();
  });

  it('as the own avatar, shows the photo and the name of who signed in', async () => {
    const auth = fakeAuthStore('authenticated', USER);
    let url: string | null = null;
    TestBed.configureTestingModule({
      providers: [auth.provider, { provide: OwnPhoto, useValue: { url: () => url } }],
    });
    const initials = TestBed.createComponent(OwnAvatar);
    await initials.whenStable();
    expect(textOf(initials.nativeElement as HTMLElement)).toBe('MS');

    url = 'blob:me';
    const photo = TestBed.createComponent(OwnAvatar);
    await photo.whenStable();
    expect((photo.nativeElement as HTMLElement).querySelector('img')!.src).toBe('blob:me');
  });
});
