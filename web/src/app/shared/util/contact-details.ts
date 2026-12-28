/**
 * Acha telefone, e-mail, rede social ou link num texto que a outra parte vai ler: até o pagamento, ninguém passa contato a
 * ninguém. A regra que vale é a do servidor (`ContactDetails`); esta diz a mesma coisa antes do envio, e as duas mudam
 * juntas. Oito números em dois grupos de quatro, com ou sem o 9, o DDD e o 55, são um telefone: um CEP, uma data e "12000
 * BTUs" não têm essa forma.
 */
const PHONE =
  /(?:^|[^0-9])(?:\+?55[\s.-]*)?(?:\(?0?[0-9]{2}\)?[\s.-]*)?(?:9[\s.-]*)?[0-9]{4}[\s.-]*[0-9]{4}(?![0-9])/;
const ADDRESS = /@[a-z0-9_]|https?:|www\.|[a-z0-9]\.(?:com|net|org|app)\b|wa\.me/i;

export const hasContact = (text: string): boolean => PHONE.test(text) || ADDRESS.test(text);

/** O que a tela diz quando acha um. */
export const CONTACT_PROBLEM =
  'Tire telefone, e-mail ou link. O contato é liberado depois do pagamento.';
