import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { installMatchMedia } from '../../../testing/match-media';
import { WIDE_QUERY, mediaQuery } from './media-query';

@Component({ template: '{{ wide() ? "wide" : "narrow" }}' })
class Host {
  protected readonly wide = mediaQuery(WIDE_QUERY);
}

describe('mediaQuery', () => {
  const render = async (): Promise<ComponentFixture<Host>> => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return fixture;
  };
  const text = (fixture: ComponentFixture<Host>): string =>
    (fixture.nativeElement as HTMLElement).textContent;

  it('starts from what the browser says now', async () => {
    installMatchMedia(false, true);

    expect(text(await render())).toBe('wide');
  });

  it('follows the changes while the component lives', async () => {
    const media = installMatchMedia(false, false);
    const fixture = await render();
    expect(text(fixture)).toBe('narrow');

    media.setWide(true);
    await fixture.whenStable();

    expect(text(fixture)).toBe('wide');
  });

  it('stops listening when the component goes away', async () => {
    const media = installMatchMedia(false, false);
    const fixture = await render();
    expect(media.listenerCount()).toBe(1);

    fixture.destroy();

    expect(media.listenerCount()).toBe(0);
  });

  it('counts as narrow where the browser has no matchMedia', async () => {
    (window as { matchMedia?: unknown }).matchMedia = undefined;

    expect(text(await render())).toBe('narrow');
  });
});
