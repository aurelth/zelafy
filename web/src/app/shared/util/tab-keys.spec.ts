import { moveAmongTabs } from './tab-keys';

const ORDER = ['a', 'b', 'c'] as const;

describe('moveAmongTabs', () => {
  let tabs: HTMLElement[];

  beforeEach(() => {
    document.body.innerHTML = `<div>${ORDER.map((id) => `<button role="tab" id="${id}"></button>`).join('')}</div>`;
    tabs = [...document.body.querySelectorAll<HTMLElement>('[role="tab"]')];
  });

  afterEach(() => {
    document.body.innerHTML = '';
  });

  const press = (key: string, current: (typeof ORDER)[number]) => {
    let next: string | null = null;
    const event = new KeyboardEvent('keydown', { key, cancelable: true });
    const tab = tabs[ORDER.indexOf(current)];
    tab.addEventListener('keydown', (e) => (next = moveAmongTabs(e, ORDER, current)), {
      once: true,
    });
    tab.dispatchEvent(event);
    return { next, prevented: event.defaultPrevented, focused: document.activeElement?.id };
  };

  it.each([
    ['ArrowRight', 'a', 'b'],
    ['ArrowRight', 'c', 'a'],
    ['ArrowLeft', 'b', 'a'],
    ['ArrowLeft', 'a', 'c'],
    ['Home', 'c', 'a'],
    ['End', 'a', 'c'],
  ] as const)('%s on "%s" goes to "%s", taking the focus', (key, current, next) => {
    expect(press(key, current)).toEqual({ next, prevented: true, focused: next });
  });

  it('leaves any other key alone', () => {
    expect(press('Enter', 'a')).toEqual({ next: null, prevented: false, focused: '' });
  });
});
