import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { jest } from '@jest/globals';
import { RETURN_URL_PARAM, currentReturnUrl, safeReturnUrl } from './return-url';

describe('safeReturnUrl', () => {
  it('uses the parameter "voltar"', () => {
    expect(RETURN_URL_PARAM).toBe('voltar');
  });

  it.each(['/', '/admin', '/perfil/editar', '/atender/documentos', '/a_b-c/9'])(
    'accepts the internal path %s',
    (path) => {
      expect(safeReturnUrl(path)).toBe(path);
    },
  );

  it.each([
    ['another site', 'https://outro.site/admin'],
    ['a protocol-relative address', '//outro.site/admin'],
    ['a protocol-relative address with a backslash', '/\\outro.site'],
    ['a backslash', '\\admin'],
    ['a script', 'javascript:alert(1)'],
    ['a path without the leading slash', 'admin'],
    ['an encoded slash', '/%2F%2Foutro.site'],
    ['a query string', '/admin?x=1'],
    ['an anchor', '/admin#topo'],
    ['a space', '/ admin'],
    ['a line break', '/admin\n//outro.site'],
    ['a colon', '/a:b'],
    ['an empty text', ''],
    ['a very long path', `/${'a'.repeat(101)}`],
  ])('refuses %s', (_name, value) => {
    expect(safeReturnUrl(value)).toBeNull();
  });

  it('accepts the longest allowed path', () => {
    const path = `/${'a'.repeat(100)}`;

    expect(safeReturnUrl(path)).toBe(path);
  });

  it.each([null, undefined, 42, {}, ['/admin']])('refuses what is not a text: %p', (value) => {
    expect(safeReturnUrl(value)).toBeNull();
  });
});

describe('currentReturnUrl', () => {
  const openedAt = (url: string): Router => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const router = TestBed.inject(Router);
    jest.spyOn(router, 'url', 'get').mockReturnValue(url);
    return router;
  };

  afterEach(() => {
    jest.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  it.each([
    ['the sign-in page', '/entrar?voltar=%2Fatender', '/atender'],
    ['the signup page', '/cadastro?voltar=%2Fadmin%2Fsem-acesso', '/admin/sem-acesso'],
  ])('reads the place to return to from %s', (_name, url, expected) => {
    expect(currentReturnUrl(openedAt(url))).toBe(expected);
  });

  it.each([
    ['no parameter', '/entrar'],
    ['an empty parameter', '/entrar?voltar='],
    ['another site', '/entrar?voltar=https%3A%2F%2Foutro.site'],
    ['another parameter', '/entrar?destino=%2Fadmin'],
  ])('is null with %s', (_name, url) => {
    expect(currentReturnUrl(openedAt(url))).toBeNull();
  });
});
