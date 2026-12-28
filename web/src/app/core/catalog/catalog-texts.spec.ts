import { CATALOG, CURITIBA, servicesOf } from '../../../testing/catalog-fakes';
import {
  chosenCategories,
  citiesInSentence,
  cityLabels,
  onlyInSantaCatarina,
  servicesLine,
} from './catalog-texts';

const named = (...names: string[]) => names.map((name) => ({ code: name, name }));

describe('the texts of the catalog', () => {
  describe('servicesLine', () => {
    it('joins the services as a sentence, with the capital only in the first', () => {
      expect(servicesLine(named('Instalação', 'Limpeza', 'Manutenção'))).toBe(
        'Instalação, limpeza e manutenção',
      );
    });

    it('stops at the third', () => {
      expect(servicesLine(named('Um', 'Dois', 'Três', 'Quatro'))).toBe('Um, dois e três');
    });

    it('keeps an acronym in capitals', () => {
      expect(servicesLine(named('Quadros', 'TV na parede'))).toBe('Quadros e TV na parede');
    });

    it('is empty when there is no service', () => {
      expect(servicesLine([])).toBe('');
    });
  });

  describe('chosenCategories', () => {
    const labels = (codes: readonly string[]) =>
      chosenCategories(CATALOG.categories, codes).map(({ label }) => label);

    it('says only the name of the category when the person does all of it', () => {
      expect(labels(servicesOf('painting', 'air-conditioning'))).toEqual([
        'Ar-condicionado',
        'Pintura',
      ]);
    });

    it('says which services otherwise, in the order of the catalog', () => {
      expect(labels(['electrical-panel', 'electrical-shower'])).toEqual([
        'Elétrica: Chuveiro e Quadro de energia',
      ]);
    });

    it('leaves out a code it does not know', () => {
      expect(labels(['nothing'])).toEqual([]);
    });
  });

  describe('the cities', () => {
    const [blumenau, florianopolis] = CATALOG.cities;

    it('need only the name while all of them are in Santa Catarina', () => {
      expect(onlyInSantaCatarina(CATALOG.cities)).toBe(true);
      expect(cityLabels([blumenau, florianopolis])).toEqual(['Blumenau', 'Florianópolis']);
      expect(citiesInSentence([blumenau, florianopolis])).toBe('Blumenau e Florianópolis');
      expect(citiesInSentence([blumenau, florianopolis], 'ou')).toBe('Blumenau ou Florianópolis');
    });

    it('take the state once one of them is outside it', () => {
      expect(onlyInSantaCatarina([blumenau, CURITIBA])).toBe(false);
      expect(cityLabels([blumenau, CURITIBA])).toEqual(['Blumenau, SC', 'Curitiba, PR']);
      expect(citiesInSentence([blumenau, CURITIBA])).toBe('Blumenau (SC) e Curitiba (PR)');
    });
  });
});
