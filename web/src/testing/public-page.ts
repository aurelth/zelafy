import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthStatus } from '../app/core/auth/auth.store';
import { USER } from './auth-fakes';
import { fakeAuthStore, textOf } from './auth-store-fake';
import { fakeCatalog } from './catalog-fakes';
import { installMatchMedia } from './match-media';

/** Monta uma página pública (cabeçalho da web, topo do celular, rodapé) como a vê quem não entrou, quem entrou ou a sessão ainda sendo lida. */
export async function renderPublicPage(
  page: Type<unknown>,
  status: AuthStatus = 'anonymous',
): Promise<HTMLElement> {
  installMatchMedia(false);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      fakeAuthStore(status, status === 'authenticated' ? USER : null).provider,
      fakeCatalog().provider,
    ],
  });
  const fixture = TestBed.createComponent(page);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

/** O endereço do link (dentro de `<main>`) que tem este texto. */
export function hrefOf(page: HTMLElement, label: string): string | null | undefined {
  return [...page.querySelectorAll('main a')]
    .find((a) => textOf(a) === label)
    ?.getAttribute('href');
}
