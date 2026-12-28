import { computed, signal } from '@angular/core';
import {
  POSTAL_CODE_DIGITS,
  formatPostalCode,
  postalCodeDigits,
} from '../../shared/util/postal-code';
import { ProblemCodes, toProblem } from '../http/problem';
import { AddressApi } from './address.api';
import { Address, addressLine } from './address.models';

/** O que se sabe do CEP digitado. */
type Lookup =
  | { readonly kind: 'none' }
  | { readonly kind: 'searching' }
  | { readonly kind: 'found'; readonly address: Address }
  | { readonly kind: 'failed'; readonly text: string; readonly final: boolean };

const NONE: Lookup = { kind: 'none' };
export const POSTAL_CODE_INCOMPLETE = 'Digite o CEP com 8 números.';
const NOT_FOUND = 'Não achamos esse CEP. Confira os números.';
const TOO_MANY = 'Foram muitas buscas seguidas. Espere um pouco e tente de novo.';
const UNAVAILABLE = 'Não deu para conferir o CEP agora. Tente de novo em instantes.';

/**
 * O CEP que a pessoa está digitando e o endereço dele, procurado assim que os 8 números estão lá. É o mesmo na Home e no
 * pedido. Quem usa cria o seu.
 */
export class PostalCodeSearch {
  private readonly lookup = signal<Lookup>(NONE);
  private readonly typed = signal('');
  private search: Promise<void> = Promise.resolve();
  private seq = 0;

  /** O CEP como aparece no campo. */
  readonly postalCode = this.typed.asReadonly();
  /** Os 8 números ainda não estão lá. */
  readonly incomplete = computed(() => this.lookup().kind === 'none');
  readonly searching = computed(() => this.lookup().kind === 'searching');
  readonly address = computed(() => {
    const lookup = this.lookup();
    return lookup.kind === 'found' ? lookup.address : null;
  });
  readonly addressText = computed(() => {
    const address = this.address();
    return address && addressLine(address);
  });
  /** O que dizer quando a busca não achou o endereço. */
  readonly failure = computed(() => {
    const lookup = this.lookup();
    return lookup.kind === 'failed' ? lookup.text : null;
  });

  constructor(private readonly api: AddressApi) {}

  /** Um CEP completo é procurado na hora; mudar um número esquece o endereço de antes. */
  write(input: string): void {
    const before = postalCodeDigits(this.typed());
    const digits = postalCodeDigits(input);
    this.typed.set(formatPostalCode(digits));
    if (digits === before) {
      return;
    }
    this.seq++;
    this.lookup.set(NONE);
    if (digits.length === POSTAL_CODE_DIGITS) {
      this.search = this.find(digits);
    }
  }

  /** Um endereço já conferido (o da Home, no pedido; ou o mesmo, com o que o servidor acabou de dizer da cidade). */
  put(address: Address): void {
    this.seq++;
    this.typed.set(formatPostalCode(address.postalCode));
    this.lookup.set({ kind: 'found', address });
  }

  /** Espera a busca que está em andamento; se a última falhou por algo passageiro, tenta mais uma vez. */
  async settle(): Promise<void> {
    const lookup = this.lookup();
    if (lookup.kind === 'failed' && !lookup.final) {
      this.seq++;
      this.search = this.find(postalCodeDigits(this.typed()));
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
