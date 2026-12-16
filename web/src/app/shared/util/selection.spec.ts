import { onlyOptions, toggled } from './selection';

const OPTIONS = ['a', 'b', 'c', 'd'];

describe('toggled', () => {
  it('marks an option that was not marked', () => {
    expect(toggled(OPTIONS, ['a'], 'c')).toEqual(['a', 'c']);
  });

  it('unmarks an option that was marked', () => {
    expect(toggled(OPTIONS, ['a', 'c'], 'a')).toEqual(['c']);
  });

  it('keeps the order of the options, whatever order the person marked them in', () => {
    expect(toggled(OPTIONS, ['d', 'b'], 'a')).toEqual(['a', 'b', 'd']);
  });

  it('marks the first option of an empty choice and unmarks the last one left', () => {
    expect(toggled(OPTIONS, [], 'b')).toEqual(['b']);
    expect(toggled(OPTIONS, ['b'], 'b')).toEqual([]);
  });

  it('drops what is not an option and never repeats one', () => {
    expect(toggled(OPTIONS, ['old', 'b', 'b'], 'c')).toEqual(['b', 'c']);
  });

  it('does not change the list it was given', () => {
    const current = ['a'];

    toggled(OPTIONS, current, 'b');

    expect(current).toEqual(['a']);
  });
});

describe('onlyOptions', () => {
  it('keeps the options that came, in the order of the options', () => {
    expect(onlyOptions(OPTIONS, ['c', 'a'])).toEqual(['a', 'c']);
  });

  it('leaves out what is not an option and does not repeat one', () => {
    expect(onlyOptions(OPTIONS, ['x', 'b', 'b'])).toEqual(['b']);
  });

  it('gives an empty list when nothing is an option', () => {
    expect(onlyOptions(OPTIONS, ['x'])).toEqual([]);
    expect(onlyOptions(OPTIONS, [])).toEqual([]);
  });
});
