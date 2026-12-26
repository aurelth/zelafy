import { FIT, covering, cropOf, fitted, hold, wheelZoom, zoomStep, zoomTo } from './zoom-view';

const MAX = 4;

describe('zoom view', () => {
  describe('zoomTo', () => {
    it('zooms around the center when no point is given', () => {
      expect(zoomTo(FIT, 2, MAX)).toEqual({ zoom: 2, x: 0, y: 0 });
    });

    it('keeps the point under the mouse in its place', () => {
      const before = { zoom: 1.5, x: 20, y: -10 };
      const at = { x: 90, y: 50 };

      const after = zoomTo(before, 3, MAX, at);

      // O ponto da foto que estava em `at`, medido na foto sem zoom, é o mesmo antes e depois.
      expect((at.x - after.x) / after.zoom).toBeCloseTo((at.x - before.x) / before.zoom);
      expect((at.y - after.y) / after.zoom).toBeCloseTo((at.y - before.y) / before.zoom);
    });

    it('never goes over the limit of the window nor under the whole photo', () => {
      expect(zoomTo(FIT, 9, MAX).zoom).toBe(MAX);
      expect(zoomTo(FIT, 9, 3).zoom).toBe(3);
      expect(zoomTo({ zoom: 2, x: 80, y: 40 }, 0.3, MAX)).toEqual({ zoom: 1, x: 40, y: 20 });
    });
  });

  it.each([
    [1, 1, 1.5],
    [1.5, 1, 2],
    [1.37, 1, 1.5],
    [1.37, -1, 1],
    [2.7, -1, 2.5],
    [2, -1, 1.5],
    [1, -1, 1],
    [4, 1, 4],
    [3.8, 1, 4],
  ] as const)('from %f, the step %i goes to %f', (zoom, direction, expected) => {
    expect(zoomStep(zoom, direction, { max: MAX, step: 0.5 })).toBe(expected);
  });

  it('zooms in when the wheel goes up, out when it goes down, and faster with a pinch', () => {
    expect(wheelZoom(2, -100, false)).toBeGreaterThan(2);
    expect(wheelZoom(2, 100, false)).toBeLessThan(2);
    expect(wheelZoom(2, -10, true)).toBeGreaterThan(wheelZoom(2, -10, false));
    expect(wheelZoom(wheelZoom(2, -100, false), 100, false)).toBeCloseTo(2);
  });

  it('fits the photo in its space without cropping it, lying down or standing up', () => {
    expect(fitted({ width: 4000, height: 2000 }, { width: 800, height: 600 })).toEqual({
      width: 800,
      height: 400,
    });
    expect(fitted({ width: 1000, height: 2000 }, { width: 800, height: 600 })).toEqual({
      width: 300,
      height: 600,
    });
    expect(fitted({ width: 0, height: 0 }, { width: 800, height: 600 })).toEqual({
      width: 0,
      height: 0,
    });
  });

  describe('hold', () => {
    const photo = { width: 800, height: 400 };
    const stage = { width: 800, height: 600 };

    it('lets the photo go only up to its own edge', () => {
      expect(hold({ zoom: 2, x: 999, y: -999 }, photo, stage)).toEqual({
        zoom: 2,
        x: 400,
        y: -100,
      });
      expect(hold({ zoom: 2, x: -30, y: 12 }, photo, stage)).toEqual({ zoom: 2, x: -30, y: 12 });
    });

    it('keeps in the center what fits whole, in each direction by itself', () => {
      const held = hold({ zoom: 1.25, x: 50, y: 50 }, photo, stage);

      expect(held.x).toBe(50);
      expect(held.y).toBeCloseTo(0);
    });
  });

  it('covers its space with the photo without stretching it, lying down or standing up', () => {
    const box = { width: 280, height: 280 };
    expect(covering({ width: 4000, height: 2000 }, box)).toEqual({ width: 560, height: 280 });
    expect(covering({ width: 1000, height: 2000 }, box)).toEqual({ width: 280, height: 560 });
    expect(covering({ width: 0, height: 10 }, box)).toEqual({ width: 0, height: 0 });
  });

  describe('cropOf', () => {
    const photo = { width: 1000, height: 2000 };

    it('takes the middle square of the photo when nothing was moved', () => {
      expect(cropOf(FIT, photo, 250)).toEqual({ x: 0, y: 500, side: 1000 });
      expect(cropOf({ ...FIT, zoom: 2 }, photo, 250)).toEqual({ x: 250, y: 750, side: 500 });
    });

    it('follows the drag: the photo pulled down and to the right shows what was above and to the left', () => {
      expect(cropOf({ zoom: 2, x: 25, y: 100 }, photo, 250)).toEqual({ x: 200, y: 550, side: 500 });
    });

    it('never leaves the photo while the drag is held inside it', () => {
      const box = { width: 250, height: 250 };
      const pulled = hold({ zoom: 1.5, x: 999, y: -999 }, covering(photo, box), box);

      const crop = cropOf(pulled, photo, 250);

      expect(crop.x).toBeCloseTo(0);
      expect(crop.y + crop.side).toBeCloseTo(2000);
    });
  });
});
