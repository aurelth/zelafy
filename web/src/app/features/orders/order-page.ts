import { ChangeDetectionStrategy, Component, effect, inject, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { TextArea } from '../../shared/ui/text-area/text-area';
import { OrderDraft } from './order-draft';
import { OrderPhotos } from './order-photos';
import { OrderPlace } from './order-place';
import { OrderSent } from './order-sent';
import { OrderServicePicker } from './order-service';
import { OrderWhen } from './order-when';
import { ORDER_LIMITS } from './order.models';
import { QuestionField } from './question-field';

/**
 * "Descreva o que você precisa" (desenho aprovado em 2026-12-28): o pedido inteiro numa página só, aberta a todos. Quem não
 * entrou preenche tudo e só entra na conta na hora de enviar; o que escreveu fica no `OrderDraft`. Depois de enviado, a
 * mesma página diz o que acontece agora.
 */
@Component({
  selector: 'zf-order-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    Icon,
    Notice,
    OrderPhotos,
    OrderPlace,
    OrderSent,
    OrderServicePicker,
    OrderWhen,
    QuestionField,
    RouterLink,
    SiteFooter,
    SiteHeader,
    TextArea,
  ],
  host: { class: 'flex min-h-dvh flex-col' },
  template: `
    <zf-site-header />
    <main
      class="mx-auto flex w-full max-w-[768px] flex-1 flex-col gap-[18px] px-5 pt-3 pb-7 md:gap-5 md:px-6 md:pt-10 md:pb-16"
    >
      @if (draft.sent(); as order) {
        <h1 class="m-0 flex min-h-[46px] items-center text-[22px] leading-[1.15] md:text-4xl">
          Seu pedido
        </h1>
        <zf-order-sent [order]="order" />
      } @else {
        <div class="flex items-center gap-3 md:flex-col md:items-start md:gap-5">
          <a zfButton="square" routerLink="/" aria-label="Voltar ao início" class="md:hidden">
            <zf-icon name="chevron-left" />
          </a>
          <a
            routerLink="/"
            aria-label="Voltar ao início"
            class="text-ink-muted hover:text-ink hidden min-h-11 items-center gap-1.5 text-sm font-bold md:inline-flex"
          >
            <zf-icon name="chevron-left" [size]="18" />
            Início
          </a>
          <h1 class="m-0 text-[22px] leading-[1.15] md:text-4xl md:leading-[1.1]">
            Descreva o que você precisa
          </h1>
        </div>
        <p class="text-ink-muted m-0 hidden text-base leading-normal md:block">
          Quanto mais detalhes, melhores as propostas.
        </p>

        <form
          class="flex flex-col gap-6.5 md:gap-7"
          novalidate
          aria-label="Pedido"
          (submit)="submit($event)"
        >
          @if (draft.returned()) {
            <p
              role="status"
              class="bg-info text-on-info m-0 flex items-start gap-2.5 rounded-[14px] px-4 py-3.5 text-[15px] leading-[1.45] font-semibold"
            >
              <zf-icon name="check" [strokeWidth]="2.4" class="mt-px" />
              Você entrou, e o seu pedido continua aqui. Confira e envie.
            </p>
          }

          <zf-order-service />

          @if (draft.questionsFailed()) {
            <div class="flex flex-col items-start gap-3">
              <zf-notice kind="error"
                >Não deu para carregar as perguntas deste serviço agora.</zf-notice
              >
              <button type="button" zfButton="outline" (click)="draft.loadQuestions()">
                Tentar de novo
              </button>
            </div>
          }
          @if (draft.ownQuestions().length > 0) {
            <section
              aria-labelledby="own-questions"
              class="border-line bg-surface flex flex-col gap-5 rounded-[18px] border p-5"
            >
              <h2 id="own-questions" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
                Conte mais sobre o serviço
              </h2>
              @for (question of draft.ownQuestions(); track question.id) {
                <zf-question-field [question]="question" />
              }
            </section>
          }

          <zf-order-place />

          @for (question of draft.commonQuestions(); track question.id) {
            <zf-question-field big [question]="question" />
          }

          <section class="flex flex-col gap-3">
            <h2 class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
              Descreva o que você precisa
            </h2>
            <zf-text-area
              label="Descrição"
              placeholder="Ex.: o chuveiro parou de esquentar ontem à noite."
              [maxlength]="limits.descriptionMax"
              [invalid]="draft.descriptionProblem() !== null"
              [describedBy]="draft.descriptionProblem() ? 'description-problem' : null"
              [(value)]="draft.description"
            />
            @if (draft.descriptionProblem(); as text) {
              <zf-notice id="description-problem" kind="error">{{ text }}</zf-notice>
            }
          </section>

          <zf-order-photos />
          <zf-order-when />

          <div class="flex flex-col gap-3">
            @if (draft.summary(); as text) {
              <zf-notice kind="error">{{ text }}</zf-notice>
            }
            <button
              type="submit"
              zfButton
              class="h-14 font-extrabold"
              [attr.aria-busy]="draft.busy() ? 'true' : null"
            >
              Enviar pedido
            </button>
            <p class="text-ink-muted m-0 flex items-start gap-2.5 text-[13px] leading-normal">
              <zf-icon name="lock" [size]="18" class="text-link" />
              Os profissionais veem só o bairro e a cidade. O endereço completo e o seu telefone
              aparecem depois do pagamento.
            </p>
          </div>
        </form>
      }
    </main>
    <zf-site-footer />
  `,
})
export class OrderPage {
  protected readonly draft = inject(OrderDraft);
  protected readonly limits = ORDER_LIMITS;

  constructor() {
    void this.draft.open();
    // O cartão "Pedido enviado" toma o lugar de um formulário comprido: a página volta ao topo.
    effect(() => {
      if (this.draft.sent() !== null) {
        untracked(() => {
          window.scrollTo({ top: 0 });
        });
      }
    });
  }

  protected submit(event: Event): void {
    event.preventDefault();
    void this.draft.send();
  }
}
