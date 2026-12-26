import { chooseFile, photoFile } from '../../../testing/file-events';
import { IMAGE_MAX_BYTES, IMAGE_TYPES_ACCEPTED, imageFileProblem, takeFile } from './image-file';

describe('image file', () => {
  it('takes JPG and PNG up to 10 MB, like the API', () => {
    expect(IMAGE_TYPES_ACCEPTED).toEqual(['image/jpeg', 'image/png']);
    expect(IMAGE_MAX_BYTES).toBe(10 * 1024 * 1024);
    expect(imageFileProblem(photoFile())).toBeNull();
    expect(imageFileProblem(photoFile('a.png', 'image/png', IMAGE_MAX_BYTES))).toBeNull();
  });

  it('refuses another type first, and then a photo over the limit', () => {
    expect(imageFileProblem(photoFile('a.heic', 'image/heic'))).toBe('type');
    expect(imageFileProblem(photoFile('a.mp4', 'video/mp4', IMAGE_MAX_BYTES + 1))).toBe('type');
    expect(imageFileProblem(photoFile('a.jpg', 'image/jpeg', IMAGE_MAX_BYTES + 1))).toBe('size');
  });

  it('takes the chosen file and clears the field, so the same one can be chosen again', () => {
    const input = document.createElement('input');
    const taken: (File | null)[] = [];
    input.addEventListener('change', (event) => taken.push(takeFile(event)));
    const file = photoFile();
    input.value = 'x';

    chooseFile(input, file);
    chooseFile(input, null);

    expect(taken).toEqual([file, null]);
    expect(input.value).toBe('');
  });
});
