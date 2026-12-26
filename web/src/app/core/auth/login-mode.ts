import { Injectable, inject, signal } from '@angular/core';
import { ResolveFn } from '@angular/router';
import { AuthApi } from './auth.api';

/** Quanto a tela de entrar espera a resposta do servidor antes de aparecer pedindo o código. */
export const LOGIN_MODE_WAIT_MS = 3000;

/**
 * Como se entra neste ambiente. Quem decide é o servidor (a mesma imagem roda em todos os ambientes), e na dúvida
 * (sem resposta, com erro ou demorando) vale o caminho de sempre: pedir o código por SMS.
 */
@Injectable({ providedIn: 'root' })
export class LoginMode {
  private readonly api = inject(AuthApi);
  private readonly required = signal(true);
  private answered = false;

  readonly codeRequired = this.required.asReadonly();

  /** Pergunta ao servidor uma vez; se a pergunta falhar, a próxima visita à tela pergunta de novo. Nunca lança. */
  async load(): Promise<void> {
    if (this.answered) {
      return;
    }
    let timer: ReturnType<typeof setTimeout> | undefined;
    const tooLate = new Promise<void>((resolve) => {
      timer = setTimeout(resolve, LOGIN_MODE_WAIT_MS);
    });
    await Promise.race([this.ask(), tooLate]);
    clearTimeout(timer);
  }

  private async ask(): Promise<void> {
    try {
      const mode = await this.api.loginMode();
      this.required.set(mode.codeRequired);
      this.answered = true;
    } catch {
      this.required.set(true);
    }
  }
}

/** A tela de entrar só aparece depois de saber o modo, para o texto e o botão não trocarem na frente da pessoa. */
export const loginModeKnown: ResolveFn<void> = () => inject(LoginMode).load();
