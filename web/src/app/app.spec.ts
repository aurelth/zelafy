import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { installMatchMedia } from '../testing/match-media';
import { App } from './app';
import { appConfig } from './app.config';
import { routes } from './app.routes';

describe('App', () => {
  beforeEach(() => {
    localStorage.clear();
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  it('creates the root component with a router outlet', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('router-outlet')).not.toBeNull();
  });

  it('shows the home page at the root', async () => {
    const harness = await RouterTestingHarness.create('/');

    expect(harness.routeNativeElement!.querySelector('zf-home-web h1')?.textContent).toContain(
      'O serviço que você precisa',
    );
  });

  it('sends unknown addresses back to the root', async () => {
    const harness = await RouterTestingHarness.create('/nao-existe');

    expect(TestBed.inject(Router).url).toBe('/');
    expect(harness.routeNativeElement!.querySelector('zf-home-web')).not.toBeNull();
  });

  it('applies the theme as soon as the app starts', async () => {
    TestBed.resetTestingModule();
    document.documentElement.removeAttribute('data-theme');
    TestBed.configureTestingModule({
      providers: [...appConfig.providers, provideHttpClientTesting()],
    });

    await TestBed.inject(ApplicationInitStatus).donePromise;
    TestBed.tick();

    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
  });
});
