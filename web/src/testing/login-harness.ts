import { jest } from '@jest/globals';
import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AuthApi } from '../app/core/auth/auth.api';
import { AuthStore } from '../app/core/auth/auth.store';
import { ApiMock, createApiMock } from './auth-fakes';
import { installMatchMedia } from './match-media';

/**
 * Só o relógio dos intervalos (a contagem) e a data são falsos: o agendador do Angular continua
 * usando os temporizadores de verdade, e o teste controla o tempo da contagem com advanceTimersByTime.
 */
export function fakeCountdownClock(): void {
  jest.useFakeTimers({
    doNotFake: [
      'setTimeout',
      'clearTimeout',
      'setImmediate',
      'clearImmediate',
      'requestAnimationFrame',
      'cancelAnimationFrame',
      'queueMicrotask',
      'nextTick',
      'performance',
    ],
  });
}

export interface Harness<T> {
  fixture: ComponentFixture<T>;
  root: HTMLElement;
  api: ApiMock;
  signIn: jest.Mock<(login: unknown) => Promise<void>>;
  navigate: jest.SpiedFunction<Router['navigateByUrl']>;
  settle: () => Promise<void>;
  $: <E extends Element = HTMLElement>(selector: string) => E | null;
  $$: <E extends Element = HTMLElement>(selector: string) => E[];
  text: () => string;
  type: (input: HTMLInputElement, value: string) => Promise<void>;
  click: (element: Element | null) => Promise<void>;
  submit: () => Promise<void>;
}

/** Monta uma tela com a API e o AuthStore falsos e devolve ajudantes para mexer nela como a pessoa mexeria. */
export async function renderPage<T>(
  component: Type<T>,
  extraProviders: unknown[] = [],
): Promise<Harness<T>> {
  // O botão de tema do cabeçalho lê a preferência do aparelho, e o jsdom não tem matchMedia.
  installMatchMedia(false);
  const api = createApiMock();
  const signIn = jest.fn<(login: unknown) => Promise<void>>().mockResolvedValue(undefined);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      { provide: AuthApi, useValue: api },
      { provide: AuthStore, useValue: { signIn } },
      ...(extraProviders as never[]),
    ],
  });
  const navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  const fixture = TestBed.createComponent(component);
  const root = fixture.nativeElement as HTMLElement;
  document.body.appendChild(root);
  await fixture.whenStable();

  const settle = async (): Promise<void> => {
    await Promise.resolve();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
  };

  return {
    fixture,
    root,
    api,
    signIn,
    navigate,
    settle,
    $: <E extends Element = HTMLElement>(selector: string) => root.querySelector<E>(selector),
    $$: <E extends Element = HTMLElement>(selector: string) => [
      ...root.querySelectorAll<E>(selector),
    ],
    text: () => root.textContent.replace(/\s+/g, ' ').trim(),
    type: async (input, value) => {
      input.value = value;
      input.dispatchEvent(new Event('input'));
      await settle();
    },
    click: async (element) => {
      (element as HTMLElement).click();
      await settle();
    },
    submit: async () => {
      root.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
      await settle();
    },
  };
}
