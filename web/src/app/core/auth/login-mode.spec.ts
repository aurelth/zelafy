import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { ApiMock, createApiMock, networkFailure } from '../../../testing/auth-fakes';
import { AuthApi } from './auth.api';
import { LOGIN_MODE_WAIT_MS, LoginMode } from './login-mode';

describe('LoginMode', () => {
  let api: ApiMock;
  let mode: LoginMode;

  beforeEach(() => {
    api = createApiMock();
    TestBed.configureTestingModule({ providers: [{ provide: AuthApi, useValue: api }] });
    mode = TestBed.inject(LoginMode);
  });

  afterEach(() => {
    jest.useRealTimers();
  });

  it('asks for the code until the server says otherwise', () => {
    expect(mode.codeRequired()).toBe(true);
    expect(api.loginMode).not.toHaveBeenCalled();
  });

  it('follows what the server says, and asks only once', async () => {
    api.loginMode.mockResolvedValue({ codeRequired: false });

    await mode.load();
    await mode.load();

    expect(mode.codeRequired()).toBe(false);
    expect(api.loginMode).toHaveBeenCalledTimes(1);
  });

  it('keeps asking for the code when the server requires it', async () => {
    api.loginMode.mockResolvedValue({ codeRequired: true });

    await mode.load();

    expect(mode.codeRequired()).toBe(true);
  });

  it('asks for the code when the question fails, and asks the server again on the next visit', async () => {
    api.loginMode.mockRejectedValueOnce(networkFailure());
    await mode.load();
    expect(mode.codeRequired()).toBe(true);

    api.loginMode.mockResolvedValueOnce({ codeRequired: false });
    await mode.load();

    expect(mode.codeRequired()).toBe(false);
  });

  it('does not hold the sign-in page when the server takes too long', async () => {
    jest.useFakeTimers();
    api.loginMode.mockReturnValue(new Promise(() => undefined));
    let opened = false;

    const loading = mode.load().then(() => {
      opened = true;
    });
    await jest.advanceTimersByTimeAsync(LOGIN_MODE_WAIT_MS - 1);
    expect(opened).toBe(false);
    await jest.advanceTimersByTimeAsync(1);
    await loading;

    expect(opened).toBe(true);
    expect(mode.codeRequired()).toBe(true);
  });
});
