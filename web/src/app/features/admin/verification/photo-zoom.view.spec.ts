import { FIT, MAX_ZOOM, fitted, hold, wheelZoom, zoomStep, zoomTo } from './photo-zoom.view';

describe('photo zoom view', () => {
  describe('zoomTo', () => {
    it('zooms around the center when no point is given', () => {
      expect(zoomTo(FIT, 2)).toEqual({ zoom: 2, x: 0, y: 0 });
    });

    it('keeps the point under the mouse in its place', () => {
      const before = { zoom: 1.5, x: 20, y: -10 };
      const at = { x: 90, y: 50 };

      const after = zoomTo(before, 3, at);

      // O ponto da foto que estava em `at`, medido na foto sem zoom, é o mesmo antes e depois.
      expect((at.x - after.x) / after.zoom).toBeCloseTo((at.x - before.x) / before.zoom);
      expect((at.y - after.y) / after.zoom).toBeCloseTo((at.y - before.y) / before.zoom);
    });

    it('never goes over 400% nor under the whole photo, which is always centered', () => {
      expect(zoomTo(FIT, 9).zoom).toBe(MAX_ZOOM);
      expect(zoomTo({ zoom: 2, x: 80, y: 40 }, 0.3, { x: 10, y: 10 })).toEqual(FIT);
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
    expect(zoomStep(zoom, direction)).toBe(expected);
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
});
