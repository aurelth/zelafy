import { jest } from '@jest/globals';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { USER, apiFailure, deferred, networkFailure } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { chooseFile, photoFile } from '../../../testing/file-events';
import { fakeObjectUrls } from '../../../testing/object-urls';
import { CurrentUser, RoleCode } from '../../core/auth/auth.models';
import { ProfilePhotoApi } from '../../core/auth/profile-photo.api';
import { PhotoCard, PhotoTexts } from './photo-card';
import { OpenedPhoto, PhotoFiles } from '../../shared/util/photo-files';

const CROPPED = new Blob(['jpg'], { type: 'image/jpeg' });
const OPENED: OpenedPhoto = {
  url: 'blob:escolhida',
  image: document.createElement('canvas'),
  size: { width: 1400, height: 2800 },
};
const WITH_PHOTO: CurrentUser = { ...USER, photoId: 'p1' };

describe('PhotoCard', () => {
  let auth: AuthStoreFake;
  let api: { [K in keyof ProfilePhotoApi]: jest.Mock<ProfilePhotoApi[K]> };
  let files: { [K in keyof PhotoFiles]: jest.Mock<PhotoFiles[K]> };
  let fixture: ComponentFixture<PhotoCard>;

  const root = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const el = (selector: string): HTMLElement | null => root().querySelector<HTMLElement>(selector);
  const section = (): HTMLElement => el('section')!;
  const crop = (): HTMLElement | null => el('zf-photo-crop [role="dialog"]');
  const confirm = (): HTMLElement | null => el('zf-remove-photo [role="dialog"]');
  const input = (): HTMLInputElement => el('input[type="file"]') as HTMLInputElement;
  const alert = (): string | null => {
    const found = section().querySelector('[role="alert"]');
    return found && textOf(found);
  };
  const statuses = (): string[] => [...section().querySelectorAll('[role="status"]')].map(textOf);
  const names = (place: Element): string[] => [...place.querySelectorAll('button')].map(textOf);
  const settle = async (): Promise<void> => {
    await new Promise((resolve) => setTimeout(resolve, 0));
    await fixture.whenStable();
  };
  const press = async (name: string, place: Element = section()): Promise<void> => {
    [...place.querySelectorAll('button')].find((b) => textOf(b) === name)!.click();
    await settle();
  };
  const choose = async (file: File | null = photoFile()): Promise<void> => {
    chooseFile(input(), file);
    await settle();
  };
  const save = async (): Promise<void> => {
    await choose();
    await press('Salvar foto', crop()!);
  };

  const render = async (user: CurrentUser = USER): Promise<void> => {
    auth = fakeAuthStore('authenticated', user);
    auth.setUser.mockImplementation((changed) => {
      auth.user.set(changed);
    });
    TestBed.configureTestingModule({
      providers: [
        auth.provider,
        { provide: ProfilePhotoApi, useValue: api },
        { provide: PhotoFiles, useValue: files },
      ],
    });
    fixture = TestBed.createComponent(PhotoCard);
    document.body.appendChild(root());
    await settle();
  };

  beforeEach(() => {
    fakeObjectUrls();
    api = {
      get: jest.fn<ProfilePhotoApi['get']>().mockResolvedValue(new Blob(['x'])),
      set: jest.fn<ProfilePhotoApi['set']>().mockResolvedValue(WITH_PHOTO),
      remove: jest.fn<ProfilePhotoApi['remove']>().mockResolvedValue(USER),
    };
    files = {
      open: jest.fn<PhotoFiles['open']>().mockResolvedValue(OPENED),
      close: jest.fn<PhotoFiles['close']>(),
      crop: jest.fn<PhotoFiles['crop']>().mockResolvedValue(CROPPED),
      fit: jest.fn<PhotoFiles['fit']>(),
    };
  });

  afterEach(() => {
    root().remove();
    document.body.style.overflow = '';
  });

  it.each<[RoleCode[], keyof typeof PhotoTexts]>([
    [['professional'], 'professional'],
    [['client'], 'client'],
    [['admin'], 'admin'],
    [['client', 'professional'], 'professional'],
    [['client', 'admin'], 'client'],
    [['professional', 'admin'], 'professional'],
  ])('says who sees the photo of someone with the roles %j', async (roles, text) => {
    await render({ ...USER, roles });

    expect(textOf(el('section p')!)).toBe(PhotoTexts[text]);
  });

  it('without a photo, shows the initials and offers to add one, and only that', async () => {
    await render();

    expect(textOf(el('zf-own-avatar')!)).toBe('MS');
    expect(names(section())).toEqual(['Adicionar foto']);
    expect(textOf(section())).toContain('JPG ou PNG · até 10 MB · opcional');
    expect(input().accept).toBe('image/jpeg,image/png');
    expect(alert()).toBeNull();
    expect(statuses()).toEqual([]);
  });

  it('with a photo, shows it and offers to change and to remove it', async () => {
    await render(WITH_PHOTO);

    expect(el('zf-own-avatar img')!.getAttribute('src')).toMatch(/^blob:/);
    expect(names(section())).toEqual(['Trocar foto', 'Remover foto']);
  });

  it('opens the menu of the device to choose the photo', async () => {
    await render();
    const opened = jest.spyOn(input(), 'click').mockImplementation(() => undefined);

    await press('Adicionar foto');

    expect(opened).toHaveBeenCalledTimes(1);
  });

  it('does nothing when the choice is given up', async () => {
    await render();

    await choose(null);

    expect(files.open).not.toHaveBeenCalled();
    expect(crop()).toBeNull();
  });

  it('saves the cropped photo at once and shows it everywhere without reading it back', async () => {
    await render();
    const file = photoFile();

    await choose(file);
    expect(files.open).toHaveBeenCalledWith(file);
    await press('Salvar foto', crop()!);

    expect(files.crop.mock.calls[0][0]).toBe(OPENED);
    expect(files.crop.mock.calls[0][1].side).toBeCloseTo(1120);
    expect(api.set.mock.calls).toEqual([[CROPPED]]);
    expect(auth.setUser).toHaveBeenCalledWith(WITH_PHOTO);
    expect(api.get).not.toHaveBeenCalled();
    expect(crop()).toBeNull();
    expect(files.close).toHaveBeenCalledWith(OPENED);
    expect(el('zf-own-avatar img')).not.toBeNull();
    expect(statuses()).toEqual(['Foto atualizada.']);
    expect(names(section())).toEqual(['Trocar foto', 'Remover foto']);
  });

  it('gives up without saving, letting the photo go', async () => {
    await render();
    await choose();

    await press('Cancelar', crop()!);

    expect(crop()).toBeNull();
    expect(files.close).toHaveBeenCalledWith(OPENED);
    expect(api.set).not.toHaveBeenCalled();
    expect(statuses()).toEqual([]);
  });

  it('lets the open photo go when the person leaves the page', async () => {
    await render();
    await choose();

    fixture.destroy();

    expect(files.close).toHaveBeenCalledWith(OPENED);
  });

  it('says it is sending, fades the circle and does not send twice', async () => {
    const slow = deferred<CurrentUser>();
    api.set.mockReturnValue(slow.promise);
    await render(WITH_PHOTO);
    const opened = jest.spyOn(input(), 'click').mockImplementation(() => undefined);

    await save();
    expect(statuses()).toEqual(['Enviando a foto…']);
    expect(el('zf-own-avatar')!.className).toContain('opacity-45');
    expect(names(section())).toEqual(['Trocar foto']);
    expect(section().querySelector('button')!.getAttribute('aria-busy')).toBe('true');
    await press('Trocar foto');
    expect(opened).not.toHaveBeenCalled();

    slow.resolve({ ...USER, photoId: 'p2' });
    await settle();
    expect(statuses()).toEqual(['Foto atualizada.']);
    expect(el('zf-own-avatar')!.className).not.toContain('opacity-45');
    expect(section().querySelector('button')!.getAttribute('aria-busy')).toBeNull();
  });

  it.each([
    ['photo.heic', 'image/heic', undefined, PhotoTexts.type],
    ['photo.jpg', 'image/jpeg', 10 * 1024 * 1024 + 1, PhotoTexts.size],
  ])('refuses %s before opening it', async (name, type, bytes, text) => {
    await render();

    await choose(photoFile(name, type, bytes));

    expect(alert()).toBe(text);
    expect(files.open).not.toHaveBeenCalled();
    expect(names(section())).toEqual(['Adicionar foto']);
  });

  it('refuses a file that only has the name of a photo, and takes the message away on the next choice', async () => {
    files.open.mockRejectedValueOnce(new Error('não é imagem'));
    await render();

    await choose();
    expect(alert()).toBe(PhotoTexts.type);
    expect(crop()).toBeNull();

    await choose();
    expect(alert()).toBeNull();
    expect(crop()).not.toBeNull();
  });

  it('says the file does not serve when it cannot be cropped', async () => {
    files.crop.mockRejectedValue(new Error('sem canvas'));
    await render();

    await save();

    expect(alert()).toBe(PhotoTexts.type);
    expect(crop()).toBeNull();
    expect(files.close).toHaveBeenCalledWith(OPENED);
    expect(api.set).not.toHaveBeenCalled();
  });

  it.each([
    ['without a connection', networkFailure()],
    ['with the server down', apiFailure(500, 'internal.error')],
    ['over the limit of uploads', apiFailure(429, 'http.rate_limited')],
  ])('keeps the cropped photo to try again %s', async (_cause, failure) => {
    api.set.mockRejectedValueOnce(failure);
    await render(WITH_PHOTO);

    await save();
    expect(alert()).toBe(PhotoTexts.failed);
    expect(names(section())).toEqual(['Tentar de novo']);
    expect(auth.setUser).not.toHaveBeenCalled();

    await press('Tentar de novo');
    expect(api.set.mock.calls).toEqual([[CROPPED], [CROPPED]]);
    expect(files.open).toHaveBeenCalledTimes(1);
    expect(alert()).toBeNull();
    expect(statuses()).toEqual(['Foto atualizada.']);
    expect(names(section())).toEqual(['Trocar foto', 'Remover foto']);
  });

  it('does not offer to try again a photo the server refused', async () => {
    api.set.mockRejectedValue(apiFailure(400, 'identity.photo.format_invalid'));
    await render();

    await save();

    expect(alert()).toBe(PhotoTexts.type);
    expect(names(section())).toEqual(['Adicionar foto']);
  });

  it('tells who had the photo taken down by the team, until they send another', async () => {
    await render({ ...USER, photoRemovedByTeam: true });
    expect(alert()).toBe(PhotoTexts.takenDown);
    expect(names(section())).toEqual(['Adicionar foto']);

    await save();

    expect(alert()).toBeNull();
  });

  describe('removing', () => {
    beforeEach(() => render(WITH_PHOTO));

    it('asks first, and "Manter foto" changes nothing', async () => {
      await press('Remover foto');
      expect(textOf(confirm()!)).toBe(
        'Remover sua foto? No lugar dela voltam as iniciais do seu nome. Você pode colocar outra quando quiser. Manter foto Remover',
      );

      await press('Manter foto', confirm()!);

      expect(confirm()).toBeNull();
      expect(api.remove).not.toHaveBeenCalled();
    });

    it('brings the initials back, says so, and puts the focus on the button that stayed', async () => {
      await press('Remover foto');

      await press('Remover', confirm()!);

      expect(auth.setUser).toHaveBeenCalledWith(USER);
      expect(confirm()).toBeNull();
      expect(textOf(el('zf-own-avatar')!)).toBe('MS');
      expect(statuses()).toEqual(['Foto removida.']);
      expect(names(section())).toEqual(['Adicionar foto']);
      expect(textOf(document.activeElement!)).toBe('Adicionar foto');
    });

    it('sends it once, and stays open to try again when it fails', async () => {
      const slow = deferred<CurrentUser>();
      api.remove.mockReturnValueOnce(slow.promise);
      await press('Remover foto');
      await press('Remover', confirm()!);
      const remove = [...confirm()!.querySelectorAll('button')].at(-1)!;
      expect(remove.getAttribute('aria-busy')).toBe('true');
      await press('Remover', confirm()!);
      expect(api.remove).toHaveBeenCalledTimes(1);

      slow.reject(networkFailure());
      await settle();
      expect(textOf(confirm()!.querySelector('[role="alert"]')!)).toBe(
        'Não conseguimos remover a foto agora. Confira sua conexão e tente de novo.',
      );
      expect(remove.getAttribute('aria-busy')).toBeNull();

      await press('Manter foto', confirm()!);
      await press('Remover foto');
      expect(confirm()!.querySelector('[role="alert"]')).toBeNull();
      await press('Remover', confirm()!);
      expect(confirm()).toBeNull();
      expect(statuses()).toEqual(['Foto removida.']);
    });

    it('takes the last message away when something else starts', async () => {
      await save();
      expect(statuses()).toEqual(['Foto atualizada.']);
      await press('Remover foto');
      expect(statuses()).toEqual([]);
    });
  });
});
