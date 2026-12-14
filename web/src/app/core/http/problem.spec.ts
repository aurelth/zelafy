import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { toProblem } from './problem';

const failure = (status: number, body: unknown, headers: Record<string, string> = {}) =>
  new HttpErrorResponse({ status, error: body, headers: new HttpHeaders(headers), url: '/api/x' });

describe('toProblem', () => {
  it('reads the code, the detail and the extra fields of a ProblemDetails', () => {
    const problem = toProblem(
      failure(400, {
        status: 400,
        code: 'identity.code.rejected',
        detail: 'Código incorreto.',
        attemptsLeft: 2,
      }),
    );

    expect(problem).toEqual({
      status: 400,
      code: 'identity.code.rejected',
      detail: 'Código incorreto.',
      errors: {},
      retryAfterSeconds: null,
      attemptsLeft: 2,
    });
  });

  it('reads retryAfterSeconds from the body', () => {
    const problem = toProblem(
      failure(
        429,
        { code: 'identity.login.locked', retryAfterSeconds: 892 },
        { 'Retry-After': '5' },
      ),
    );

    expect(problem.retryAfterSeconds).toBe(892);
  });

  it('falls back to the Retry-After header when the body has no wait', () => {
    const problem = toProblem(failure(429, { code: 'http.rate_limited' }, { 'Retry-After': '90' }));

    expect(problem.retryAfterSeconds).toBe(90);
  });

  it('ignores a Retry-After header that is not a number of seconds', () => {
    const problem = toProblem(
      failure(
        429,
        { code: 'http.rate_limited' },
        { 'Retry-After': 'Wed, 21 Oct 2026 07:28:00 GMT' },
      ),
    );

    expect(problem.retryAfterSeconds).toBeNull();
  });

  it('keeps the validation errors by field, with the field names as sent', () => {
    const problem = toProblem(
      failure(400, {
        code: 'validation.failed',
        errors: { Name: ['curto'], Role: ['inválido', 7], Other: 'x' },
      }),
    );

    expect(problem.errors).toEqual({ Name: ['curto'], Role: ['inválido'] });
  });

  it('ignores an errors field that is not an object', () => {
    expect(toProblem(failure(400, { code: 'validation.failed', errors: ['x'] })).errors).toEqual(
      {},
    );
  });

  it('turns a missing response (no network) into the network problem', () => {
    const problem = toProblem(
      new HttpErrorResponse({ status: 0, error: new ProgressEvent('error') }),
    );

    expect(problem.code).toBe('network');
    expect(problem.status).toBe(0);
  });

  it('turns a body that is not ours (a proxy error page) into a generic code by status', () => {
    const problem = toProblem(failure(502, '<html>Bad Gateway</html>'));

    expect(problem.code).toBe('http.502');
    expect(problem.status).toBe(502);
  });

  it('turns an unknown error into the network problem', () => {
    expect(toProblem(new Error('boom')).code).toBe('network');
    expect(toProblem(null).code).toBe('network');
  });

  it('ignores non-numeric extra fields', () => {
    const problem = toProblem(
      failure(429, { code: 'x', retryAfterSeconds: '90', attemptsLeft: Number.NaN }),
    );

    expect(problem.retryAfterSeconds).toBeNull();
    expect(problem.attemptsLeft).toBeNull();
  });
});
