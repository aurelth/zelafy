import { formatFileSize } from './file-size';

describe('formatFileSize', () => {
  it.each([
    [0, '0 B'],
    [800, '800 B'],
    [1023, '1023 B'],
    [1024, '1 KB'],
    [524288, '512 KB'],
    [1048575, '1024 KB'],
    [1048576, '1 MB'],
    [2202009, '2,1 MB'],
    [5 * 1024 * 1024, '5 MB'],
    [10 * 1024 * 1024, '10 MB'],
  ])('writes %i bytes as "%s"', (bytes, text) => {
    expect(formatFileSize(bytes)).toBe(text);
  });

  it('writes the decimal part with a comma, as in Portuguese', () => {
    expect(formatFileSize(1572864)).toBe('1,5 MB');
  });
});
