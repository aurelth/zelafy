import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { textOf } from '../../../testing/auth-store-fake';
import { Verification, VerificationStatus } from '../atender/professional-profile.models';
import { VerificationCard } from './verification-card';

const verification = (status: VerificationStatus, note = ''): Verification => ({
  status,
  note,
  documents: [],
});

describe('VerificationCard', () => {
  const render = async (value: Verification): Promise<HTMLElement> => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(VerificationCard);
    fixture.componentRef.setInput('verification', value);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const card = (page: HTMLElement) => page.querySelector('section')!;
  const chip = (page: HTMLElement) => page.querySelector('section > div > div > span')!;
  const tile = (page: HTMLElement) => page.querySelector('section > div > span')!;
  const action = (page: HTMLElement) => page.querySelector<HTMLAnchorElement>('a');

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('is a section named by its title', async () => {
    const page = await render(verification('incomplete'));

    expect(card(page).getAttribute('aria-labelledby')).toBe('verification-title');
    expect(textOf(page.querySelector('#verification-title')!)).toBe(
      'Envie seus documentos para aparecer na busca',
    );
  });

  describe('"Falta enviar" (the documents were not sent yet)', () => {
    let page: HTMLElement;
    beforeEach(async () => {
      page = await render(verification('incomplete'));
    });

    it('says what is missing and why, with the approved texts', () => {
      expect(textOf(chip(page))).toBe('Falta enviar');
      expect(textOf(card(page))).toContain(
        'Falta o último passo do seu cadastro. Depois que você enviar, a equipe do Zelafy confere cada documento antes de mostrar o seu perfil aos clientes.',
      );
    });

    it('stands out in orange: tinted card with an orange border, orange tile and chip', () => {
      for (const token of ['bg-attention-soft', 'border-attention', 'border-[1.5px]']) {
        expect(card(page).classList.contains(token)).toBe(true);
      }
      expect(tile(page).classList.contains('bg-attention')).toBe(true);
      expect(chip(page).classList.contains('bg-attention')).toBe(true);
      expect(chip(page).classList.contains('text-on-accent')).toBe(true);
      expect(tile(page).classList.contains('text-on-accent')).toBe(true);
    });

    it('has "Enviar documentos", a link to the documents step', () => {
      expect(textOf(action(page)!)).toBe('Enviar documentos');
      expect(action(page)!.getAttribute('href')).toBe('/atender/documentos');
    });

    it('draws the upload arrow on the tile and on the chip', () => {
      expect(tile(page).querySelector('zf-icon')).not.toBeNull();
      expect(chip(page).querySelector('zf-icon')).not.toBeNull();
    });
  });

  describe('"Em análise" (the team is checking)', () => {
    let page: HTMLElement;
    beforeEach(async () => {
      page = await render(verification('in-review'));
    });

    it('says the team is checking, with the approved texts', () => {
      expect(textOf(chip(page))).toBe('Em análise');
      expect(textOf(page.querySelector('h2')!)).toBe('Estamos conferindo seus documentos');
      expect(textOf(card(page))).toContain(
        'A equipe do Zelafy confere cada documento antes de mostrar o seu perfil na busca. Avisamos assim que terminar.',
      );
    });

    it('is yellow and has no button: there is nothing for the person to do', () => {
      expect(tile(page).classList.contains('bg-accent-soft')).toBe(true);
      expect(chip(page).classList.contains('bg-accent-soft')).toBe(true);
      expect(card(page).classList.contains('border-line')).toBe(true);
      expect(action(page)).toBeNull();
    });
  });

  describe('"Documento verificado" (approved)', () => {
    let page: HTMLElement;
    beforeEach(async () => {
      page = await render(verification('approved'));
    });

    it('says the person was approved, with the approved texts', () => {
      expect(textOf(chip(page))).toBe('Documento verificado');
      expect(textOf(page.querySelector('h2')!)).toBe('Você foi aprovado');
      expect(textOf(card(page))).toContain(
        'Seu perfil já pode aparecer na busca e você pode receber pedidos de clientes perto de você.',
      );
    });

    it('uses the verified colors of the seal', () => {
      expect(tile(page).classList.contains('bg-verified')).toBe(true);
      expect(chip(page).classList.contains('bg-verified')).toBe(true);
      expect(chip(page).classList.contains('text-on-verified')).toBe(true);
    });

    it('has "Ir para o painel", which goes to "Em breve" while there is no panel', () => {
      expect(textOf(action(page)!)).toBe('Ir para o painel');
      expect(action(page)!.getAttribute('href')).toBe('/em-breve');
    });
  });

  describe('"Precisa de ajuste" (the team asked for a change)', () => {
    it('gives the reason of the team and a way to send the photos again', async () => {
      const page = await render(
        verification('needs-adjustment', 'A selfie ficou escura. Tire outra com mais luz.'),
      );

      expect(textOf(chip(page))).toBe('Precisa de ajuste');
      expect(textOf(page.querySelector('h2')!)).toBe('Não conseguimos aprovar ainda');
      expect(textOf(card(page))).toContain(
        'Motivo: A selfie ficou escura. Tire outra com mais luz.',
      );
      expect(textOf(action(page)!)).toBe('Enviar novamente');
      expect(action(page)!.getAttribute('href')).toBe('/atender/documentos');
    });

    it('has the red border and the red tile and chip', async () => {
      const page = await render(verification('needs-adjustment', 'Foto escura.'));

      expect(card(page).classList.contains('border-danger')).toBe(true);
      expect(card(page).classList.contains('border-[1.5px]')).toBe(true);
      expect(tile(page).classList.contains('bg-danger-soft')).toBe(true);
      expect(chip(page).classList.contains('bg-danger-soft')).toBe(true);
      expect(chip(page).classList.contains('text-danger')).toBe(true);
    });

    it('writes the reason as plain text, never as HTML', async () => {
      const page = await render(
        verification('needs-adjustment', '<b>Foto</b> <img src=x onerror=alert(1)>'),
      );

      expect(card(page).querySelector('b, img')).toBeNull();
      expect(textOf(card(page))).toContain('Motivo: <b>Foto</b> <img src=x onerror=alert(1)>');
    });

    it('trims the reason', async () => {
      const page = await render(verification('needs-adjustment', '  Foto escura.  \n'));

      expect(textOf(card(page))).toContain('Motivo: Foto escura.');
    });

    it.each([[''], ['   ']])(
      'says a change was asked for when the team left no reason (%j)',
      async (note) => {
        const page = await render(verification('needs-adjustment', note));

        expect(textOf(card(page))).not.toContain('Motivo:');
        expect(textOf(card(page))).toContain(
          'A equipe do Zelafy pediu um ajuste nos seus documentos. Envie as fotos de novo.',
        );
      },
    );
  });

  it('changes with the state it is given', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(VerificationCard);
    fixture.componentRef.setInput('verification', verification('incomplete'));
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(textOf(page.querySelector('h2')!)).toBe('Envie seus documentos para aparecer na busca');

    fixture.componentRef.setInput('verification', verification('in-review'));
    await fixture.whenStable();

    expect(textOf(page.querySelector('h2')!)).toBe('Estamos conferindo seus documentos');
  });
});
