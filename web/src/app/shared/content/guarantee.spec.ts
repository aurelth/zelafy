import { GUARANTEE, GUARANTEE_DAYS } from './guarantee';

describe('the Garantia Zelafy texts', () => {
  it('lasts 30 days, as decided on 2026-12-18 and as the Termos (section 5.4) say', () => {
    expect(GUARANTEE_DAYS).toBe(30);
  });

  it.each(Object.entries(GUARANTEE))(
    'says "%s" with the 30-day deadline and no other deadline',
    (_where, text) => {
      expect(text).toContain('em até 30 dias depois do serviço');
      const deadlines = [...text.matchAll(/(\d+)\s*dias/g)].map((match) => match[1]);
      expect(deadlines).toEqual(['30']);
    },
  );

  it('always speaks of a defect of execution, never of any problem', () => {
    for (const text of Object.values(GUARANTEE)) {
      expect(text.toLowerCase()).toContain('defeito de execução');
    }
  });
});
