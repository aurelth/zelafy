import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AddressApi } from '../../core/address/address.api';
import { Address, addressLine } from '../../core/address/address.models';
import { AuthStore } from '../../core/auth/auth.store';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import {
  POSTAL_CODE_DIGITS,
  formatPostalCode,
  postalCodeDigits,
} from '../../shared/util/postal-code';
import { JOIN_FAILED } from '../waiting-list/waiting-card';

/** O que se sabe do CEP digitado. */
type Lookup =
  | { readonly kind: 'none' }
  | { readonly kind: 'searching' }
  | { readonly kind: 'found'; readonly address: Address }
  | { readonly kind: 'failed'; readonly text: string; readonly final: boolean };

/** A janela aberta: escolher o serviço e o CEP, a cidade que ainda não atendemos ou "você está na lista". */
export type RequestWindowStep = 'pick' | 'outside' | 'joined';

const NONE: Lookup = { kind: 'none' };
const INCOMPLETE = 'Digite o CEP com 8 números.';
const NOT_FOUND = 'Não achamos esse CEP. Confira os números.';
const TOO_MANY = 'Foram muitas buscas seguidas. Espere um pouco e tente de novo.';
const UNAVAILABLE = 'Não deu para conferir o CEP agora. Tente de novo em instantes.';

/**
 * O começo do pedido na Home (desenho aprovado em 2026-12-26): a categoria, o serviço e o CEP. O formulário do topo (web) e
 * a janela que abre ao tocar numa categoria escrevem na mesma escolha. O endereço é procurado assim que o CEP fica
 * completo. Uma instância por Home; nada disto é guardado ao sair.
 */
@Injectable()
export class RequestDesk {
  private readonly api = inject(AddressApi);
  private readonly auth = inject(AuthStore);
  private readonly catalog = inject(CatalogStore);
  private readonly router = inject(Router);

  private readonly categoryCode = signal<string | null>(null);
  private readonly serviceCode = signal<string | null>(null);
  private readonly lookup = signal<Lookup>(NONE);
  private search: Promise<void> = Promise.resolve();
  private seq = 0;
  /** A pessoa já tentou seguir: só então o que falta vira erro. */
  private readonly tried = signal(false);

  readonly postalCode = signal('');
  readonly step = signal<RequestWindowStep | null>(null);
  readonly busy = signal(false);
  readonly joinProblem = signal<string | null>(null);

  readonly category = computed(
    () => this.catalog.categories().find(({ code }) => code === this.categoryCode()) ?? null,
  );
  readonly service = computed(
    () => this.category()?.services.find(({ code }) => code === this.serviceCode()) ?? null,
  );

  readonly searching = computed(() => this.lookup().kind === 'searching');
  readonly address = computed(() => {
    const lookup = this.lookup();
    return lookup.kind === 'found' ? lookup.address : null;
  });
  readonly addressText = computed(() => {
    const address = this.address();
    return address && addressLine(address);
  });

  readonly categoryMissing = computed(() => this.tried() && this.category() === null);
  readonly serviceMissing = computed(() => this.tried() && this.service() === null);
  readonly postalCodeProblem = computed(() => {
    const lookup = this.lookup();
    if (lookup.kind === 'failed') {
      return lookup.text;
    }
    return this.tried() && lookup.kind === 'none' ? INCOMPLETE : null;
  });

  chooseCategory(code: string | null): void {
    if (code !== this.categoryCode()) {
      this.categoryCode.set(code);
      this.serviceCode.set(null);
    }
  }

  chooseService(code: string | null): void {
    this.serviceCode.set(code);
  }

  /** Um CEP completo é procurado na hora; mudar um número esquece o endereço de antes. */
  writePostalCode(input: string): void {
    const before = postalCodeDigits(this.postalCode());
    const digits = postalCodeDigits(input);
    this.postalCode.set(formatPostalCode(digits));
    if (digits === before) {
      return;
    }
    this.seq++;
    this.lookup.set(NONE);
    if (digits.length === POSTAL_CODE_DIGITS) {
      this.search = this.find(digits);
    }
  }

  /** Tocou no cartão de uma categoria. */
  open(category: string): void {
    this.chooseCategory(category);
    this.tried.set(false);
    this.step.set('pick');
  }

  close(): void {
    this.step.set(null);
    this.tried.set(false);
    this.joinProblem.set(null);
  }

  /** "Trocar o CEP": volta à janela com a mesma escolha e o CEP em branco. */
  changePostalCode(): void {
    this.writePostalCode('');
    this.tried.set(false);
    this.joinProblem.set(null);
    this.step.set('pick');
  }

  /** "Continuar" e "Pedir orçamentos": segue se está tudo certo; numa cidade que ainda não atendemos, abre a janela. */
  async proceed(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.tried.set(true);
    if (this.service() === null || this.lookup().kind === 'none') {
      return;
    }
    this.busy.set(true);
    try {
      await this.searchAgain();
    } finally {
      this.busy.set(false);
    }
    const address = this.address();
    if (address === null) {
      return;
    }
    this.tried.set(false);
    if (address.served) {
      // O pedido ainda não existe: por ora a escolha termina aqui.
      await this.router.navigateByUrl('/em-breve');
    } else {
      this.joinProblem.set(null);
      this.step.set('outside');
    }
  }

  /** Entra na lista de espera da cidade. Quem não entrou na conta passa pela tela de entrar e continua na página da lista. */
  async join(): Promise<void> {
    const address = this.address();
    if (address === null || this.busy()) {
      return;
    }
    if (this.auth.status() !== 'authenticated') {
      await this.router.navigateByUrl(`/lista-de-espera/${address.ibgeCode}`);
      return;
    }
    this.busy.set(true);
    this.joinProblem.set(null);
    try {
      await this.api.joinWaitingList(address.ibgeCode);
      this.step.set('joined');
    } catch (error: unknown) {
      if (toProblem(error).code === ProblemCodes.waitingListCityOpen) {
        // A cidade acabou de ser ligada: a pessoa volta à escolha e segue normalmente.
        this.lookup.set({ kind: 'found', address: { ...address, served: true } });
        this.step.set('pick');
      } else {
        this.joinProblem.set(JOIN_FAILED);
      }
    } finally {
      this.busy.set(false);
    }
  }

  /** Espera a busca que está em andamento; se a última falhou por algo passageiro, tenta mais uma vez. */
  private async searchAgain(): Promise<void> {
    const lookup = this.lookup();
    if (lookup.kind === 'failed' && !lookup.final) {
      this.seq++;
      this.search = this.find(postalCodeDigits(this.postalCode()));
    }
    await this.search;
  }

  private async find(digits: string): Promise<void> {
    const { seq } = this;
    this.lookup.set({ kind: 'searching' });
    const found = await this.ask(digits);
    // Só a resposta do CEP que está no campo vale.
    if (seq === this.seq) {
      this.lookup.set(found);
    }
  }

  private async ask(digits: string): Promise<Lookup> {
    try {
      return { kind: 'found', address: await this.api.find(digits) };
    } catch (error: unknown) {
      switch (toProblem(error).code) {
        case ProblemCodes.postalCodeNotFound:
          return { kind: 'failed', text: NOT_FOUND, final: true };
        case ProblemCodes.rateLimited:
          return { kind: 'failed', text: TOO_MANY, final: false };
        default:
          return { kind: 'failed', text: UNAVAILABLE, final: false };
      }
    }
  }
}
