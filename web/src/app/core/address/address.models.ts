/** O endereço de um CEP (POST /api/marketplace/postal-code). Rua e bairro faltam no CEP único de uma cidade pequena. */
export interface Address {
  readonly postalCode: string;
  readonly street: string | null;
  readonly neighborhood: string | null;
  readonly city: string;
  readonly state: string;
  readonly ibgeCode: number;
  /** O Zelafy atende essa cidade agora. */
  readonly served: boolean;
}

/** A pessoa e uma cidade: se o Zelafy já a atende e se a pessoa está na lista de espera dela. */
export interface WaitingListPlace {
  readonly ibgeCode: number;
  readonly city: string;
  readonly state: string;
  readonly served: boolean;
  readonly joined: boolean;
}

/** "Rua XV de Novembro · Centro · Blumenau, SC"; sem rua nem bairro, só a cidade. */
export const addressLine = (address: Address): string =>
  [address.street, address.neighborhood, `${address.city}, ${address.state}`]
    .filter((part) => part !== null)
    .join(' · ');
