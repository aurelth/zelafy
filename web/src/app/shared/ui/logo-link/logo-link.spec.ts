import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LogoLink } from './logo-link';

describe('LogoLink', () => {
  const render = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(LogoLink);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('is a link to the home page, named for the screen reader', async () => {
    const link = (await render()).querySelector('a')!;

    expect(link.getAttribute('href')).toBe('/');
    expect(link.getAttribute('aria-label')).toBe('Zelafy, voltar ao início');
  });

  it('shows the Zelafy logo inside the link', async () => {
    expect((await render()).querySelector('a zf-logo')).not.toBeNull();
  });
});
