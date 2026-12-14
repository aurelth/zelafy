import { jest } from '@jest/globals';
import { DestroyRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Countdown, formatClock } from './countdown';

describe('formatClock', () => {
  it.each([
    [0, '0:00'],
    [5, '0:05'],
    [42, '0:42'],
    [60, '1:00'],
    [892, '14:52'],
    [3600, '60:00'],
    [-3, '0:00'],
    [59.9, '0:59'],
  ])('shows %f seconds as %s', (seconds, text) => {
    expect(formatClock(seconds)).toBe(text);
  });
});

describe('Countdown', () => {
  let countdown: Countdown;
  let destroy: () => void;

  beforeEach(() => {
    jest.useFakeTimers();
    let onDestroy: () => void = () => undefined;
    const destroyRef = {
      onDestroy: (callback: () => void) => {
        onDestroy = callback;
        return () => undefined;
      },
    } as unknown as DestroyRef;
    destroy = () => {
      onDestroy();
    };
    countdown = TestBed.runInInjectionContext(() => new Countdown(destroyRef));
  });

  afterEach(() => {
    jest.useRealTimers();
  });

  it('starts at zero', () => {
    expect(countdown.remaining()).toBe(0);
  });

  it('counts down one second at a time and stops at zero', () => {
    countdown.start(3);
    expect(countdown.remaining()).toBe(3);

    jest.advanceTimersByTime(1000);
    expect(countdown.remaining()).toBe(2);

    jest.advanceTimersByTime(2000);
    expect(countdown.remaining()).toBe(0);

    jest.advanceTimersByTime(5000);
    expect(countdown.remaining()).toBe(0);
    expect(jest.getTimerCount()).toBe(0);
  });

  it('follows the clock, not the number of ticks (a sleeping tab catches up)', () => {
    countdown.start(60);

    jest.setSystemTime(Date.now() + 45_000);
    jest.advanceTimersByTime(1000);

    expect(countdown.remaining()).toBe(14);
  });

  it('rounds a fraction of a second up, so it never shows 0 before the time is over', () => {
    countdown.start(1.2);

    expect(countdown.remaining()).toBe(2);
  });

  it('also rounds up on each step: half a second left still shows 1, not 0', () => {
    countdown.start(3);

    jest.setSystemTime(Date.now() + 1500);
    jest.advanceTimersByTime(1000);

    expect(countdown.remaining()).toBe(1);
    expect(jest.getTimerCount()).toBe(1);
  });

  it('restarts from the new value and leaves a single timer running', () => {
    countdown.start(10);
    jest.advanceTimersByTime(4000);

    countdown.start(30);

    expect(countdown.remaining()).toBe(30);
    expect(jest.getTimerCount()).toBe(1);
  });

  it('does not start for zero, negative or invalid seconds', () => {
    for (const seconds of [0, -5, Number.NaN, Number.POSITIVE_INFINITY]) {
      countdown.start(seconds);

      expect(countdown.remaining()).toBe(0);
      expect(jest.getTimerCount()).toBe(0);
    }
  });

  it('stop clears the timer and the remaining time', () => {
    countdown.start(10);

    countdown.stop();

    expect(countdown.remaining()).toBe(0);
    expect(jest.getTimerCount()).toBe(0);
  });

  it('stops by itself when its owner is destroyed', () => {
    countdown.start(10);

    destroy();

    expect(jest.getTimerCount()).toBe(0);
  });
});
