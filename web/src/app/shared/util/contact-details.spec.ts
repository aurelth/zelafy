import { hasContact } from './contact-details';

/** Os mesmos exemplos do servidor (ProposalTests): as duas regras dizem a mesma coisa. */
describe('hasContact', () => {
  it.each([
    '47 90000-0000',
    '(47) 90000-0000',
    '+55 47 9 0000 0000',
    '47900000000',
    '3322-1100',
    'liga 047.3322.1100 hoje',
    'rafael@exemplo.com.br',
    'segue no insta @rafaeleletrica',
    'https://exemplo.test',
    'WWW.exemplo.test',
    'rafaeleletrica.com.br',
    'wa.me/55',
  ])('finds "%s"', (text) => {
    expect(hasContact(`Faço hoje. ${text} obrigado`)).toBe(true);
    expect(hasContact(text)).toBe(true);
  });

  it.each([
    'Split de 12000 BTUs e outro de 18000 BTUs',
    'São 12000 18000 e 24000',
    'Das 09:00 às 17:00, no dia 05/01/2027 ou 06.01.2027',
    'O CEP é 89010-100, número 1200',
    'Custa R$ 1.500,00 em 10 vezes de R$ 150,00',
    'Fio de 2,5 mm. Comprimento 1200 x 600 mm',
    'Limpo o local. Comigo não tem sujeira',
    'Tomada 220 V, disjuntor de 40 A',
  ])('leaves "%s" alone', (text) => {
    expect(hasContact(text)).toBe(false);
  });
});
