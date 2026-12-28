import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AddressApi } from '../../core/address/address.api';
import { POSTAL_CODE_INCOMPLETE, PostalCodeSearch } from '../../core/address/postal-code-search';
import { AuthStore } from '../../core/auth/auth.store';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { ServiceChoice } from '../../core/catalog/service-choice';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { ORDER_PATH, OrderDraft } from '../orders/order-draft';
import { JOIN_FAILED } from '../waiting-list/waiting-card';

/** A janela aberta: escolher o serviço e o CEP, a cidade que ainda não atendemos ou "você está na lista". */
export type RequestWindowStep = 'pick' | 'outside' | 'joined';

/**
 * O começo do pedido na Home (desenho aprovado em 2026-12-26): a categoria, o serviço e o CEP. O formulário do topo (web) e
 * a janela que abre ao tocar numa categoria escrevem na mesma escolha. O endereço é procurado assim que o CEP fica
 * completo. Com tudo certo, a escolha passa para o pedido (`OrderDraft`), que continua em `/pedir`. Uma instância por Home.
 */
@Injectable()
export class RequestDesk {
  private readonly api = inject(AddressApi);
  private readonly auth = inject(AuthStore);
  private readonly draft = inject(OrderDraft);
  private readonly router = inject(Router);

  private readonly choice = new ServiceChoice(inject(CatalogStore));
  private readonly search = new PostalCodeSearch(this.api);
  /** A pessoa já tentou seguir: só então o que falta vira erro. */
  private readonly tried = signal(false);

  readonly postalCode = this.search.postalCode;
  readonly step = signal<RequestWindowStep | null>(null);
  readonly busy = signal(false);
  readonly joinProblem = signal<string | null>(null);

  readonly category = this.choice.category;
  readonly service = this.choice.service;

  readonly searching = this.search.searching;
  readonly address = this.search.address;
  readonly addressText = this.search.addressText;

  readonly categoryMissing = computed(() => this.tried() && this.category() === null);
  readonly serviceMissing = computed(() => this.tried() && this.service() === null);
  readonly postalCodeProblem = computed(
    () =>
      this.search.failure() ??
      (this.tried() && this.search.incomplete() ? POSTAL_CODE_INCOMPLETE : null),
  );

  chooseCategory(code: string | null): void {
    this.choice.chooseCategory(code);
  }

  chooseService(code: string | null): void {
    this.choice.chooseService(code);
  }

  writePostalCode(input: string): void {
    this.search.write(input);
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
    const category = this.category();
    const service = this.service();
    if (category === null || service === null || this.search.incomplete()) {
      return;
    }
    this.busy.set(true);
    try {
      await this.search.settle();
    } finally {
      this.busy.set(false);
    }
    const address = this.address();
    if (address === null) {
      return;
    }
    this.tried.set(false);
    if (address.served) {
      this.draft.start(category.code, service.code, address);
      await this.router.navigateByUrl(ORDER_PATH);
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
        this.search.put({ ...address, served: true });
        this.step.set('pick');
      } else {
        this.joinProblem.set(JOIN_FAILED);
      }
    } finally {
      this.busy.set(false);
    }
  }
}
