import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Router } from '@angular/router';
import { AddressApi } from '../../core/address/address.api';
import { Address } from '../../core/address/address.models';
import { POSTAL_CODE_INCOMPLETE, PostalCodeSearch } from '../../core/address/postal-code-search';
import { AuthStore } from '../../core/auth/auth.store';
import { RETURN_URL_PARAM } from '../../core/auth/return-url';
import { CatalogQuestion } from '../../core/catalog/catalog.models';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { ServiceChoice } from '../../core/catalog/service-choice';
import { Problem, ProblemCodes, toProblem } from '../../core/http/problem';
import { CalendarDay } from '../../shared/util/calendar-day';
import { CONTACT_PROBLEM, hasContact } from '../../shared/util/contact-details';
import { PhotoFiles } from '../../shared/util/photo-files';
import { postalCodeDigits } from '../../shared/util/postal-code';
import { OrderPhotosTray } from './order-photos-tray';
import {
  DayPeriod,
  ORDER_LIMITS,
  Order,
  OrderInput,
  OrderQuestions,
  OrderTiming,
} from './order.models';
import { OrdersApi } from './orders.api';

export const ORDER_PATH = '/pedir';

/** O que falta em "Onde vai ser?", e em que campo. */
export interface PlaceProblem {
  readonly field: 'postal-code' | 'street' | 'number';
  readonly text: string;
}

type Answers = Readonly<Record<string, readonly string[]>>;

const SEND_FAILED =
  'Não conseguimos enviar o seu pedido agora. Confira sua conexão e tente de novo.';

const UNANSWERED: Readonly<Record<CatalogQuestion['kind'], string>> = {
  one: 'Escolha uma resposta.',
  many: 'Escolha uma resposta.',
  number: 'Diga quantos.',
  text: 'Escreva a resposta.',
};

/** O que dizer de cada recusa do servidor que a tela não tinha como saber antes. */
const REFUSALS: Readonly<Record<string, string>> = {
  [ProblemCodes.orderServiceUnavailable]:
    'Este serviço não está mais disponível. Escolha outro e envie.',
  [ProblemCodes.orderAnswersInvalid]:
    'As perguntas deste serviço mudaram. Confira as respostas e envie de novo.',
  [ProblemCodes.orderHasContact]: CONTACT_PROBLEM,
  [ProblemCodes.orderScheduleInvalid]: 'A data escolhida não serve mais. Escolha outra.',
  [ProblemCodes.orderPhotosInvalid]:
    'Não conseguimos ler uma das fotos. Tire e escolha outra, ou envie sem ela.',
  [ProblemCodes.orderTooManyOpen]:
    'Você já tem 10 pedidos abertos. Cancele um em Meus pedidos para enviar outro.',
  [ProblemCodes.rateLimited]:
    'Foram muitos envios seguidos. Espere alguns minutos e tente de novo.',
};

/**
 * O pedido que a pessoa está escrevendo (desenho aprovado em 2026-12-28). Vive na memória enquanto o site está aberto:
 * começa na Home, continua em `/pedir`, espera a pessoa entrar na conta e só some quando é enviado, quando ela começa
 * outro ou quando sai da conta. Nada vai para o armazenamento do navegador, porque tem endereço e fotos.
 */
@Injectable({ providedIn: 'root' })
export class OrderDraft {
  private readonly api = inject(OrdersApi);
  private readonly auth = inject(AuthStore);
  private readonly catalog = inject(CatalogStore);
  private readonly router = inject(Router);

  private id = crypto.randomUUID();
  private readonly choice = new ServiceChoice(this.catalog);
  private readonly changing = signal(false);
  private readonly questions = signal<OrderQuestions>({ own: [], common: [] });
  private readonly answers = signal<Answers>({});
  private asking: Promise<void> = Promise.resolve();
  private asked = 0;
  /** A pessoa já tocou em "Enviar pedido": só então o que falta vira erro. */
  private readonly tried = signal(false);
  /** Foi à tela de entrar para poder enviar. */
  private awaitingSignIn = false;
  private signedIn = false;

  readonly search = new PostalCodeSearch(inject(AddressApi));
  readonly tray = new OrderPhotosTray(inject(PhotoFiles));
  readonly street = signal('');
  readonly neighborhood = signal('');
  readonly number = signal('');
  readonly complement = signal('');
  readonly description = signal('');
  readonly timing = signal<OrderTiming | null>(null);
  readonly date = signal<CalendarDay | null>(null);
  readonly period = signal<DayPeriod>('any');

  readonly busy = signal(false);
  readonly questionsFailed = signal(false);
  readonly refusal = signal<string | null>(null);
  /** Voltou da tela de entrar com o pedido guardado. */
  readonly returned = signal(false);
  readonly sent = signal<Order | null>(null);

  readonly category = this.choice.category;
  readonly service = this.choice.service;
  /** As listas de categoria e de serviço estão na tela, em vez do cartão com o que foi escolhido. */
  readonly picking = computed(() => this.service() === null || this.changing());

  readonly ownQuestions = computed(() => this.questions().own);
  readonly commonQuestions = computed(() => this.questions().common);

  /** O CEP vale para a cidade toda, ou não diz a rua ou o bairro. */
  readonly needsStreet = computed(() => {
    const address = this.search.address();
    return address !== null && (address.street === null || address.neighborhood === null);
  });
  /** A cidade do CEP, quando o Zelafy ainda não atende lá. */
  readonly outside = computed(() => {
    const address = this.search.address();
    return address !== null && !address.served ? address : null;
  });

  readonly serviceProblem = computed(() => {
    if (!this.tried() || this.service() !== null) {
      return null;
    }
    return this.category() ? 'Escolha o serviço.' : 'Escolha a categoria e o serviço.';
  });
  readonly placeProblem = computed<PlaceProblem | null>(() => {
    const failure = this.search.failure();
    if (failure !== null) {
      return { field: 'postal-code', text: failure };
    }
    return this.tried() ? this.missingPlace() : null;
  });
  readonly descriptionProblem = computed(() => {
    if (!this.tried()) {
      return null;
    }
    if (this.shortDescription()) {
      return 'Conte um pouco mais, com pelo menos 10 letras.';
    }
    return hasContact(this.description()) ? CONTACT_PROBLEM : null;
  });
  readonly timingProblem = computed(() =>
    this.tried() && this.timing() === null ? 'Escolha quando.' : null,
  );
  readonly dateProblem = computed(() =>
    this.tried() && this.timing() === 'date' && this.date() === null ? 'Escolha a data.' : null,
  );
  /** Embaixo de tudo, perto do botão: quantas coisas faltam ou o que o servidor recusou. */
  readonly summary = computed(() => {
    const missing = this.tried() ? this.missing() : 0;
    if (missing === 0) {
      return this.refusal();
    }
    return missing === 1
      ? 'Falta 1 item. Veja o que está em vermelho.'
      : `Faltam ${missing} itens. Veja o que está em vermelho.`;
  });

  private readonly shortDescription = computed(
    () => this.description().trim().length < ORDER_LIMITS.descriptionMin,
  );
  private readonly missingPlace = computed<PlaceProblem | null>(() => {
    if (this.search.incomplete()) {
      return { field: 'postal-code', text: POSTAL_CODE_INCOMPLETE };
    }
    if (this.outside() !== null) {
      return { field: 'postal-code', text: 'Use um CEP de uma cidade que já atendemos.' };
    }
    if (this.needsStreet() && !(this.street().trim() && this.neighborhood().trim())) {
      return { field: 'street', text: 'Diga a rua e o bairro.' };
    }
    return this.number().trim()
      ? null
      : { field: 'number', text: 'Diga o número. Se não tiver, escreva S/N.' };
  });
  private readonly missing = computed(() => {
    const unanswered = [...this.ownQuestions(), ...this.commonQuestions()].filter(
      (question) => this.problemOf(question) !== null,
    ).length;
    const others = [
      this.service() === null,
      this.questionsFailed(),
      this.search.failure() !== null || this.missingPlace() !== null,
      this.shortDescription() || hasContact(this.description()),
      this.tray.problem() !== null,
      this.timing() === null || (this.timing() === 'date' && this.date() === null),
    ].filter(Boolean).length;
    return unanswered + others;
  });

  constructor() {
    // Quem sai da conta não deixa o endereço e as fotos para quem usar o computador depois.
    effect(() => {
      const status = this.auth.status();
      untracked(() => {
        if (this.signedIn && status === 'anonymous' && !this.awaitingSignIn && !this.busy()) {
          this.clear();
        }
        this.signedIn = status === 'authenticated';
      });
    });
  }

  /** Vem da Home, com o serviço e o endereço. Se é o mesmo serviço do pedido que ficou pela metade, continua nele. */
  start(category: string, service: string, address: Address): void {
    if (service !== this.choice.code()) {
      this.clear();
      this.choice.chooseCategory(category);
      this.choice.chooseService(service);
    }
    this.changing.set(false);
    this.search.put(address);
  }

  /** Um pedido em branco. */
  clear(): void {
    this.id = crypto.randomUUID();
    this.choice.chooseCategory(null);
    this.choice.chooseService(null);
    this.changing.set(false);
    this.answers.set({});
    this.search.write('');
    this.tray.clear();
    for (const text of [
      this.street,
      this.neighborhood,
      this.number,
      this.complement,
      this.description,
    ]) {
      text.set('');
    }
    this.timing.set(null);
    this.date.set(null);
    this.period.set('any');
    this.tried.set(false);
    this.refusal.set(null);
    this.returned.set(false);
    this.sent.set(null);
    this.awaitingSignIn = false;
  }

  /** A página do pedido abriu. */
  async open(): Promise<void> {
    this.sent.set(null);
    this.returned.set(this.awaitingSignIn && this.auth.status() === 'authenticated');
    this.awaitingSignIn = false;
    this.loadQuestions();
    await this.catalog.load();
  }

  chooseCategory(code: string): void {
    const before = this.choice.code();
    this.choice.chooseCategory(code);
    if (this.choice.code() !== before) {
      this.loadQuestions();
    }
  }

  chooseService(code: string): void {
    const changed = code !== this.choice.code();
    this.choice.chooseService(code);
    this.changing.set(false);
    this.refusal.set(null);
    if (changed) {
      this.loadQuestions();
    }
  }

  /** "Trocar": mostra as listas de novo, com o que está escolhido marcado. */
  change(): void {
    this.changing.set(true);
  }

  loadQuestions(): void {
    this.asking = this.ask(this.choice.code());
  }

  answerOf(question: CatalogQuestion): readonly string[] {
    return this.answers()[question.id] ?? [];
  }

  answer(question: CatalogQuestion, values: readonly string[]): void {
    this.answers.update((answers) => ({ ...answers, [question.id]: values }));
  }

  questionProblem(question: CatalogQuestion): string | null {
    return this.tried() ? this.problemOf(question) : null;
  }

  chooseTiming(timing: OrderTiming): void {
    this.timing.set(timing);
  }

  /** "Enviar pedido": confere, leva quem não entrou à tela de entrar e manda. */
  async send(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.tried.set(true);
    this.refusal.set(null);
    this.busy.set(true);
    try {
      if (this.questionsFailed()) {
        this.loadQuestions();
      }
      await Promise.all([this.search.settle(), this.tray.settle(), this.asking]);
      if (this.missing() > 0) {
        return;
      }
      if (this.auth.status() !== 'authenticated') {
        await this.signIn();
        return;
      }
      const order = await this.api.submit(this.input(), this.tray.blobs());
      this.clear();
      this.sent.set(order);
    } catch (error: unknown) {
      await this.refuse(toProblem(error));
    } finally {
      this.busy.set(false);
    }
  }

  private problemOf(question: CatalogQuestion): string | null {
    const answer = this.answerOf(question).at(0);
    if (answer === undefined) {
      return question.required ? UNANSWERED[question.kind] : null;
    }
    return question.kind === 'text' && hasContact(answer) ? CONTACT_PROBLEM : null;
  }

  private async ask(service: string | null): Promise<void> {
    const turn = ++this.asked;
    this.questionsFailed.set(false);
    // As perguntas do serviço de antes saem na hora; as de todos ficam, para a tela não piscar.
    this.questions.update(({ common }) => ({ own: [], common }));
    const questions = await this.api.questions(service).catch(() => null);
    if (turn !== this.asked) {
      return;
    }
    if (questions === null) {
      this.questionsFailed.set(true);
    } else {
      this.questions.set(questions);
    }
  }

  private async signIn(): Promise<void> {
    this.awaitingSignIn = true;
    await this.router.navigate(['/entrar'], { queryParams: { [RETURN_URL_PARAM]: ORDER_PATH } });
  }

  private async refuse({ status, code }: Problem): Promise<void> {
    if (status === 401) {
      // A sessão acabou no meio do caminho: a pessoa entra de novo e o pedido continua aqui.
      await this.signIn();
      return;
    }
    const address = this.search.address();
    switch (code) {
      case ProblemCodes.orderServiceUnavailable:
        this.choice.chooseService(null);
        await this.catalog.load();
        break;
      case ProblemCodes.orderAnswersInvalid:
        this.loadQuestions();
        break;
      case ProblemCodes.orderScheduleInvalid:
        this.date.set(null);
        break;
      case ProblemCodes.orderCityNotServed:
        if (address !== null) {
          // A cidade foi desligada agora: o campo do CEP passa a dizer isso.
          this.search.put({ ...address, served: false });
        }
        return;
    }
    this.refusal.set(REFUSALS[code] ?? SEND_FAILED);
  }

  private input(): OrderInput {
    const typed = this.needsStreet();
    const dated = this.timing() === 'date';
    return {
      id: this.id,
      service: this.choice.code() ?? '',
      answers: [...this.ownQuestions(), ...this.commonQuestions()]
        .map((question) => ({ questionId: question.id, values: this.answerOf(question) }))
        .filter(({ values }) => values.length > 0),
      postalCode: postalCodeDigits(this.search.postalCode()),
      street: typed ? this.street().trim() : null,
      neighborhood: typed ? this.neighborhood().trim() : null,
      number: this.number().trim(),
      complement: this.complement().trim(),
      description: this.description().trim(),
      timing: this.timing() ?? 'flexible',
      date: dated ? this.date() : null,
      period: dated ? this.period() : null,
    };
  }
}
