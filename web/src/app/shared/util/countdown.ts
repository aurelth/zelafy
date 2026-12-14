import { DestroyRef, signal } from '@angular/core';

/** 0:42, 1:00, 14:52. Os minutos não têm limite: 3600 s é "60:00". */
export function formatClock(totalSeconds: number): string {
  const seconds = Math.max(0, Math.floor(totalSeconds));
  return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
}

/**
 * Contagem regressiva em segundos. Cada passo recalcula pelo relógio (e não "menos um"), então uma aba
 * dormindo, que o navegador faz andar devagar, volta mostrando o tempo certo. Para sozinha ao zerar e
 * quando o dono da contagem é destruído.
 */
export class Countdown {
  private readonly left = signal(0);
  private timer: ReturnType<typeof setInterval> | null = null;
  private endsAt = 0;

  /** Segundos que faltam. */
  readonly remaining = this.left.asReadonly();

  constructor(destroyRef: DestroyRef) {
    destroyRef.onDestroy(() => {
      this.stop();
    });
  }

  start(seconds: number): void {
    this.stop();
    const total = Number.isFinite(seconds) ? Math.max(0, Math.ceil(seconds)) : 0;
    this.left.set(total);
    if (total === 0) {
      return;
    }
    this.endsAt = Date.now() + total * 1000;
    this.timer = setInterval(() => {
      this.tick();
    }, 1000);
  }

  stop(): void {
    if (this.timer !== null) {
      clearInterval(this.timer);
      this.timer = null;
    }
    this.left.set(0);
  }

  private tick(): void {
    const remaining = Math.max(0, Math.ceil((this.endsAt - Date.now()) / 1000));
    this.left.set(remaining);
    if (remaining === 0 && this.timer !== null) {
      clearInterval(this.timer);
      this.timer = null;
    }
  }
}
