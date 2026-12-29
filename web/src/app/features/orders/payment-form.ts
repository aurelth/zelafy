import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { ChoiceGroup, ChoiceOption } from '../../shared/ui/choice-group/choice-group';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { TextField } from '../../shared/ui/text-field/text-field';
import { dayOf } from '../../shared/util/calendar-day';
import { missingText } from '../../shared/util/missing';
import { formatMoney } from '../../shared/util/money';
import {
  isCardNumber,
  isCpf,
  isEmail,
  isExpiry,
  maskCardNumber,
  maskCpf,
  maskExpiry,
  maskSecurityCode,
} from '../../shared/util/payer';
import { Checkout, Payment, PaymentMethod } from './hire.models';
import { deadlineText } from './order-texts';
import { simulatedCardToken } from './simulated-card';
import { TestBox } from './test-box';

const METHODS: readonly ChoiceOption<PaymentMethod>[] = [
  { value: 'pix', title: 'Pix', description: 'Aprovado na hora.', icon: 'pix' },
  {
    value: 'card',
    title: 'Cartão de crédito',
    description: 'À vista, em uma parcela.',
    icon: 'pay',
  },
];

type Field = 'cpf' | 'email' | 'number' | 'expiry' | 'code' | 'holder';
type Problems = Readonly<Record<Field, string | null>>;

const NONE: Problems = {
  cpf: null,
  email: null,
  number: null,
  expiry: null,
  code: null,
  holder: null,
};

/**
 * "Como você quer pagar?" (desenho aprovado em 2026-12-28): Pix ou cartão, quem paga, o que protege o pagamento e até quando
 * o cancelamento é grátis. O que falta só vira erro depois de tocar em pagar. O número do cartão não sai desta tela.
 */
@Component({
  selector: 'zf-payment-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, ChoiceGroup, Icon, Notice, RouterLink, TestBox, TextField],
  host: { class: 'block' },
  template: `
    <form class="flex flex-col gap-3.5 md:gap-5" novalidate (submit)="send($event)">
      <section
        aria-labelledby="payment-title"
        class="border-line bg-surface flex flex-col gap-[18px] rounded-[18px] border p-5"
      >
        <h2 id="payment-title" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
          Como você quer pagar?
        </h2>
        <zf-choice-group
          labelledBy="payment-title"
          [options]="methods"
          [value]="method()"
          (valueChange)="choose($event)"
        />
        @if (method() === 'card') {
          <div class="flex flex-col gap-1.5">
            <zf-text-field
              label="Número do cartão"
              inputmode="numeric"
              autocomplete="cc-number"
              placeholder="0000 0000 0000 0000"
              [formatter]="masks.number"
              [invalid]="problems().number !== null"
              [describedBy]="problems().number ? 'number-problem' : null"
              [(value)]="number"
            />
            @if (problems().number; as text) {
              <zf-notice id="number-problem" kind="error">{{ text }}</zf-notice>
            }
          </div>
          <div class="grid items-start gap-3 min-[360px]:grid-cols-2">
            <div class="flex min-w-0 flex-col gap-1.5">
              <zf-text-field
                label="Validade"
                inputmode="numeric"
                autocomplete="cc-exp"
                placeholder="MM/AA"
                [formatter]="masks.expiry"
                [invalid]="problems().expiry !== null"
                [describedBy]="problems().expiry ? 'expiry-problem' : null"
                [(value)]="expiry"
              />
              @if (problems().expiry; as text) {
                <zf-notice id="expiry-problem" kind="error">{{ text }}</zf-notice>
              }
            </div>
            <div class="flex min-w-0 flex-col gap-1.5">
              <zf-text-field
                label="Código de segurança"
                inputmode="numeric"
                autocomplete="cc-csc"
                placeholder="123"
                [formatter]="masks.code"
                [invalid]="problems().code !== null"
                [describedBy]="problems().code ? 'code-problem' : null"
                [(value)]="code"
              />
              @if (problems().code; as text) {
                <zf-notice id="code-problem" kind="error">{{ text }}</zf-notice>
              }
            </div>
          </div>
          <div class="flex flex-col gap-1.5">
            <zf-text-field
              label="Nome como está no cartão"
              autocomplete="cc-name"
              placeholder="MARINA SOUZA"
              [maxlength]="60"
              [formatter]="masks.holder"
              [invalid]="problems().holder !== null"
              [describedBy]="problems().holder ? 'holder-problem' : null"
              [(value)]="holder"
            />
            @if (problems().holder; as text) {
              <zf-notice id="holder-problem" kind="error">{{ text }}</zf-notice>
            }
          </div>
        }
        <div class="grid items-start gap-3.5 md:grid-cols-2">
          <div class="flex min-w-0 flex-col gap-1.5">
            <zf-text-field
              label="CPF de quem paga"
              inputmode="numeric"
              autocomplete="off"
              placeholder="000.000.000-00"
              [formatter]="masks.cpf"
              [invalid]="problems().cpf !== null"
              [describedBy]="problems().cpf ? 'cpf-problem' : null"
              [(value)]="cpf"
            />
            @if (problems().cpf; as text) {
              <zf-notice id="cpf-problem" kind="error">{{ text }}</zf-notice>
            }
          </div>
          <div class="flex min-w-0 flex-col gap-1.5">
            <zf-text-field
              type="email"
              label="E-mail para o comprovante"
              inputmode="email"
              autocomplete="email"
              placeholder="nome@exemplo.com"
              [maxlength]="254"
              [invalid]="problems().email !== null"
              [describedBy]="problems().email ? 'email-problem' : null"
              [(value)]="email"
            />
            @if (problems().email; as text) {
              <zf-notice id="email-problem" kind="error">{{ text }}</zf-notice>
            }
          </div>
        </div>
        <p [class]="hint">
          <zf-icon name="lock" [size]="18" class="text-link" />
          O Mercado Pago pede o CPF e o e-mail. O Zelafy não guarda o CPF nem os dados do cartão.
        </p>
      </section>
      <p
        class="bg-accent-soft text-on-accent m-0 flex items-start gap-3 rounded-2xl px-[18px] py-3.5 text-[15px] leading-[1.45] font-semibold"
      >
        <zf-icon name="shield" [size]="22" />
        Pagamento protegido. O valor fica guardado no Mercado Pago, e o profissional só recebe
        depois que você confirmar o serviço.
      </p>
      <p [class]="hint">
        <zf-icon name="calendar" [size]="18" class="text-link" />
        {{ cancellation() }}
      </p>
      @if (checkout().simulated) {
        <zf-test-box>
          Pagamento de teste: nada é cobrado. Use só dados inventados. Um cartão que termina em 0000
          é recusado; os outros são aprovados.
        </zf-test-box>
      }
      @if (summary(); as text) {
        <zf-notice kind="error">{{ text }}</zf-notice>
      }
      <button
        type="submit"
        zfButton
        class="h-14 font-extrabold"
        [attr.aria-busy]="busy() ? 'true' : null"
      >
        {{ action() }}
      </button>
      <p class="text-ink-muted m-0 text-center text-[13px] leading-normal">
        Ao pagar, você aceita os
        <a routerLink="/termos-de-uso" target="_blank" class="text-link font-bold underline"
          >Termos de Uso</a
        >.
      </p>
    </form>
  `,
})
export class PaymentForm {
  readonly checkout = input.required<Checkout>();
  readonly busy = input(false);
  /** Por que a última tentativa não deu certo. */
  readonly refusal = input<string | null>(null);
  readonly pay = output<Payment>();
  /** Mudou a forma de pagamento: o que a página dizia da tentativa anterior não vale mais. */
  readonly changed = output();

  protected readonly methods = METHODS;
  protected readonly masks = {
    cpf: maskCpf,
    number: maskCardNumber,
    expiry: maskExpiry,
    code: maskSecurityCode,
    holder: (text: string): string => text.toLocaleUpperCase('pt-BR'),
  };
  protected readonly hint =
    'text-ink-muted m-0 flex items-start gap-2 text-sm leading-[1.45] break-words';

  protected readonly method = signal<PaymentMethod>('pix');
  protected readonly cpf = signal('');
  protected readonly email = signal('');
  protected readonly number = signal('');
  protected readonly expiry = signal('');
  protected readonly code = signal('');
  protected readonly holder = signal('');
  private readonly tried = signal(false);

  private readonly missing = computed<Problems>(() => ({
    cpf: isCpf(this.cpf()) ? null : 'Confira o CPF.',
    email: isEmail(this.email()) ? null : 'Digite um e-mail válido.',
    ...(this.method() === 'card'
      ? {
          number: isCardNumber(this.number()) ? null : 'Confira o número do cartão.',
          expiry: isExpiry(this.expiry(), dayOf(new Date())) ? null : 'Confira a validade.',
          code: this.code().length < 3 ? '3 ou 4 números.' : null,
          holder: this.holder().trim().length < 3 ? 'Digite o nome.' : null,
        }
      : { number: null, expiry: null, code: null, holder: null }),
  }));
  protected readonly problems = computed(() => (this.tried() ? this.missing() : NONE));
  protected readonly summary = computed(
    () => missingText(Object.values(this.problems()).filter(Boolean).length) ?? this.refusal(),
  );
  protected readonly action = computed(() => {
    const amount = formatMoney(this.checkout().offer.priceCents);
    return `Pagar ${amount} com ${this.method() === 'pix' ? 'Pix' : 'cartão'}`;
  });
  protected readonly cancellation = computed(() => {
    const until = this.checkout().freeCancellationUntil;
    return until === null
      ? 'Faltam menos de 24 horas para o serviço: depois de pagar, o cancelamento é só com o suporte.'
      : `Cancelamento grátis até ${deadlineText(until)}. Você recebe todo o valor de volta.`;
  });

  protected choose(method: string | null): void {
    this.method.set(method as PaymentMethod);
    this.tried.set(false);
    this.changed.emit();
  }

  protected send(event: Event): void {
    event.preventDefault();
    this.tried.set(true);
    if (this.busy() || Object.values(this.missing()).some(Boolean)) {
      return;
    }
    const method = this.method();
    this.pay.emit({
      method,
      cpf: this.cpf(),
      email: this.email().trim(),
      cardToken: method === 'card' ? simulatedCardToken(this.number()) : null,
    });
  }
}
