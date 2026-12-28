import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { photoFile } from '../../../testing/file-events';
import { fakeObjectUrls } from '../../../testing/object-urls';
import { OpenedPhoto, PhotoFiles } from './photo-files';

describe('PhotoFiles', () => {
  let files: PhotoFiles;
  let open: Set<string>;
  let decode: jest.Mock<() => Promise<void>>;
  const canvas = HTMLCanvasElement.prototype;
  const original = Object.getOwnPropertyDescriptors(canvas);

  beforeEach(() => {
    open = fakeObjectUrls().open;
    decode = jest.fn<() => Promise<void>>().mockResolvedValue(undefined);
    HTMLImageElement.prototype.decode = decode;
    files = TestBed.inject(PhotoFiles);
  });

  afterEach(() => {
    Reflect.deleteProperty(HTMLImageElement.prototype, 'decode');
    Object.defineProperties(canvas, original);
  });

  it('opens the photo and says its size; closing lets it go', async () => {
    const photo = await files.open(photoFile());

    expect(photo.url).toBe('blob:1');
    expect((photo.image as HTMLImageElement).src).toBe('blob:1');
    expect(photo.size).toEqual({ width: 0, height: 0 });
    files.close(photo);
    expect(open.size).toBe(0);
  });

  it('fails when the browser does not understand the file, and leaves nothing open', async () => {
    decode.mockRejectedValue(new Error('não é imagem'));

    await expect(files.open(photoFile())).rejects.toThrow('não é imagem');

    expect(open.size).toBe(0);
  });

  describe('cropping', () => {
    const photo = { url: 'blob:1', image: {}, size: { width: 10, height: 10 } } as OpenedPhoto;
    const calls: unknown[][] = [];
    const paper = {
      fillStyle: '',
      imageSmoothingQuality: '',
      fillRect: (...args: unknown[]) => calls.push(['fill', paper.fillStyle, ...args]),
      drawImage: (...args: unknown[]) => calls.push(['draw', paper.imageSmoothingQuality, ...args]),
    };
    let made: { size: number[]; type?: string; quality?: number };

    beforeEach(() => {
      calls.length = 0;
      canvas.getContext = (() => paper) as unknown as typeof canvas.getContext;
      canvas.toBlob = function (this: HTMLCanvasElement, done, type, quality) {
        made = { size: [this.width, this.height], type, quality };
        done(new Blob(['jpg'], { type }));
      };
    });

    it('draws the chosen square over white paper, as a JPG of 512 points', async () => {
      const blob = await files.crop(photo, { x: 10, y: 20, side: 300 });

      expect(blob.type).toBe('image/jpeg');
      expect(made).toEqual({ size: [512, 512], type: 'image/jpeg', quality: 0.9 });
      expect(calls).toEqual([
        ['fill', '#ffffff', 0, 0, 512, 512],
        ['draw', 'high', photo.image, 10, 20, 300, 300, 0, 0, 512, 512],
      ]);
    });

    it.each([
      [3200, 2400, 1600, 1200],
      [900, 1600, 900, 1600],
      [800, 600, 800, 600],
    ])('shrinks a whole photo of %i x %i to %i x %i', async (width, height, w, h) => {
      await files.fit({ ...photo, size: { width, height } }, 1600);

      expect(made.size).toEqual([w, h]);
      expect(calls[1]).toEqual(['draw', 'high', photo.image, 0, 0, w, h]);
    });

    it('refuses a photo that would end up too thin', async () => {
      await expect(
        files.fit({ ...photo, size: { width: 3200, height: 20 } }, 1600),
      ).rejects.toThrow('pequena demais');
    });

    it('fails when the browser has no canvas or gives no photo back', async () => {
      canvas.toBlob = (done) => {
        done(null);
      };
      await expect(files.crop(photo, { x: 0, y: 0, side: 1 })).rejects.toThrow('não gerou');

      canvas.getContext = () => null;
      await expect(files.crop(photo, { x: 0, y: 0, side: 1 })).rejects.toThrow('Sem canvas');
    });
  });
});
