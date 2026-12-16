import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { textOf } from '../../../testing/auth-store-fake';
import { chooseFile, dragEvent, photoFile as photo } from '../../../testing/file-events';
import { DocumentBusy, DocumentCard } from './document-card';
import { VerificationDocument } from './professional-profile.models';

const SENT: VerificationDocument = {
  type: 'selfie',
  fileName: 'documento-frente.jpg',
  sizeBytes: 2202009,
  uploadedAt: '2026-12-16T12:00:00Z',
};

@Component({
  imports: [DocumentCard],
  template: `<zf-document-card
    code="selfie"
    title="Selfie segurando o documento"
    hint="Seu rosto e o documento precisam aparecer juntos, em local iluminado."
    [document]="document()"
    [busy]="busy()"
    [problem]="problem()"
    (picked)="picked.push($event)"
    (removed)="removed = removed + 1"
  />`,
})
class Host {
  readonly document = signal<VerificationDocument | null>(null);
  readonly busy = signal<DocumentBusy | null>(null);
  readonly problem = signal<string | null>(null);
  picked: File[] = [];
  removed = 0;
}

describe('DocumentCard', () => {
  let fixture: ComponentFixture<Host>;
  let host: Host;
  let root: HTMLElement;

  const render = async (setup: (host: Host) => void = () => undefined): Promise<void> => {
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    setup(host);
    root = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  };
  const update = async (change: (host: Host) => void): Promise<void> => {
    change(host);
    await fixture.whenStable();
  };

  const zone = (): HTMLElement => root.querySelector<HTMLElement>('label.zone')!;
  const input = (): HTMLInputElement => root.querySelector<HTMLInputElement>('input[type="file"]')!;
  const removeButton = (): HTMLButtonElement => root.querySelector<HTMLButtonElement>('button')!;

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  describe('the title and the hint', () => {
    beforeEach(() => render());

    it('is a section named by its title, with the hint under it', () => {
      const section = root.querySelector('section')!;
      const title = section.querySelector('h2')!;

      expect(textOf(title)).toBe('Selfie segurando o documento');
      expect(section.getAttribute('aria-labelledby')).toBe(title.id);
      expect(title.id).toBe('document-selfie-title');
      expect(textOf(section.querySelector('p')!)).toBe(
        'Seu rosto e o documento precisam aparecer juntos, em local iluminado.',
      );
    });
  });

  describe('with no photo yet', () => {
    beforeEach(() => render());

    it('offers the dashed zone with the text of each size and the limits', () => {
      expect(zone()).not.toBeNull();
      expect(textOf(zone())).toContain('Toque para adicionar');
      expect(textOf(zone())).toContain('Clique ou arraste o arquivo para cá');
      expect(textOf(zone())).toContain('Tirar foto ou escolher');
      expect(textOf(zone())).toContain('Escolher arquivo');
      expect(textOf(zone())).toContain('JPG ou PNG · até 10 MB');
      expect(zone().querySelector('zf-icon')).not.toBeNull();
      expect(root.querySelector('.row')).toBeNull();
    });

    it('swaps the web texts and the phone texts by size, never showing both', () => {
      const spans = [...zone().querySelectorAll('span.md\\:hidden, span.hidden')];

      expect(spans.map((span) => [textOf(span), span.className.includes('md:hidden')])).toEqual([
        ['Toque para adicionar', true],
        ['Clique ou arraste o arquivo para cá', false],
        ['Tirar foto ou escolher', true],
        ['Escolher arquivo', false],
      ]);
    });

    it('takes JPG and PNG only, with the camera as one of the choices on the phone (no "capture")', () => {
      expect(input().accept).toBe('image/jpeg,image/png');
      expect(input().hasAttribute('capture')).toBe(false);
      expect(input().multiple).toBe(false);
    });

    it('names the file field by its document, for the screen reader', () => {
      expect(input().getAttribute('aria-label')).toBe(
        'Escolher arquivo: Selfie segurando o documento',
      );
    });

    it('tells the screen the file that was chosen and clears the field, so the same photo can be chosen again', () => {
      const file = photo();
      // O jsdom não guarda o caminho de um arquivo escolhido, então o campo finge guardar para o teste ver a limpeza.
      let shown = 'C:\\fakepath\\eu.jpg';
      Object.defineProperty(input(), 'value', {
        configurable: true,
        get: () => shown,
        set: (next: string) => {
          shown = next;
        },
      });

      chooseFile(input(), file);

      expect(host.picked).toEqual([file]);
      expect(input().value).toBe('');
    });

    it('says nothing when the chooser is closed with no file', () => {
      chooseFile(input(), null);

      expect(host.picked).toEqual([]);
    });
  });

  describe('dragging a file over the zone', () => {
    beforeEach(() => render());

    it('lights the zone while a file is over it and puts it out when the file leaves', () => {
      const over = dragEvent(zone(), 'dragover');
      fixture.changeDetectorRef.detectChanges();
      expect(over.defaultPrevented).toBe(true);
      expect(zone().classList.contains('dragging')).toBe(true);

      dragEvent(zone(), 'dragleave');
      fixture.changeDetectorRef.detectChanges();
      expect(zone().classList.contains('dragging')).toBe(false);
    });

    it('lights the zone as soon as the file enters, too', () => {
      dragEvent(zone(), 'dragenter');
      fixture.changeDetectorRef.detectChanges();

      expect(zone().classList.contains('dragging')).toBe(true);
    });

    it('keeps the zone lit when the file only moves over something inside it', () => {
      dragEvent(zone(), 'dragover');
      dragEvent(zone(), 'dragleave', { relatedTarget: zone().querySelector('span') });
      fixture.changeDetectorRef.detectChanges();

      expect(zone().classList.contains('dragging')).toBe(true);
    });

    it('takes the first dropped file, puts the light out and does not let the browser open the photo', () => {
      const first = photo('um.jpg');
      dragEvent(zone(), 'dragover');

      const dropped = dragEvent(zone(), 'drop', { files: [first, photo('dois.jpg')] });
      fixture.changeDetectorRef.detectChanges();

      expect(dropped.defaultPrevented).toBe(true);
      expect(host.picked).toEqual([first]);
      expect(zone().classList.contains('dragging')).toBe(false);
    });

    it('ignores a drop that carries no file', () => {
      dragEvent(zone(), 'drop');

      expect(host.picked).toEqual([]);
    });
  });

  describe('with a photo already sent', () => {
    beforeEach(() =>
      render((host) => {
        host.document.set(SENT);
      }),
    );

    it('shows the file name and "size · enviada" in place of the zone', () => {
      const row = root.querySelector('.row')!;

      expect(textOf(row)).toContain('documento-frente.jpg');
      expect(textOf(row)).toContain('2,1 MB · enviada');
      expect(row.querySelector('zf-icon')).not.toBeNull();
      expect(zone()).toBeNull();
      expect(input()).toBeNull();
    });

    it('has a remove button named by the document, that tells the screen', () => {
      expect(removeButton().getAttribute('aria-label')).toBe(
        'Remover: Selfie segurando o documento',
      );
      expect(removeButton().type).toBe('button');

      removeButton().click();

      expect(host.removed).toBe(1);
    });

    it('goes back to the zone once the photo is removed', async () => {
      await update((host) => {
        host.document.set(null);
      });

      expect(zone()).not.toBeNull();
      expect(root.querySelector('.row')).toBeNull();
    });
  });

  describe('while it works', () => {
    it('shows "Enviando a foto…" in the zone, marks it busy and shuts the file field', async () => {
      await render((host) => {
        host.busy.set('uploading');
      });

      expect(zone().getAttribute('aria-busy')).toBe('true');
      expect(textOf(zone().querySelector('[role="status"]')!)).toBe('Enviando a foto…');
      expect(textOf(zone())).not.toContain('Escolher arquivo');
      expect(input().disabled).toBe(true);
    });

    it('does not take a dropped file while a photo is on its way', async () => {
      await render((host) => {
        host.busy.set('uploading');
      });

      dragEvent(zone(), 'dragover');
      fixture.changeDetectorRef.detectChanges();
      dragEvent(zone(), 'drop', { files: [photo()] });

      expect(zone().classList.contains('dragging')).toBe(false);
      expect(host.picked).toEqual([]);
    });

    it('is not busy when nothing is going on', async () => {
      await render();

      expect(zone().getAttribute('aria-busy')).toBeNull();
      expect(input().disabled).toBe(false);
    });

    it('marks the row busy and shuts the remove button while the photo is being removed', async () => {
      await render((host) => {
        host.document.set(SENT);
        host.busy.set('removing');
      });

      expect(root.querySelector('.row')!.getAttribute('aria-busy')).toBe('true');
      expect(removeButton().disabled).toBe(true);
    });

    it('leaves the row alone while another photo is being sent', async () => {
      await render((host) => {
        host.document.set(SENT);
        host.busy.set('uploading');
      });

      expect(root.querySelector('.row')!.getAttribute('aria-busy')).toBeNull();
      expect(removeButton().disabled).toBe(true);
    });
  });

  describe('the problem', () => {
    it('shows nothing when there is none', async () => {
      await render();

      expect(root.querySelector('[role="alert"]')).toBeNull();
    });

    it('shows it as an alert inside the card, with the zone still there for another try', async () => {
      await render((host) => {
        host.problem.set('Envie uma foto em JPG ou PNG.');
      });

      const alert = root.querySelector('section [role="alert"]')!;

      expect(textOf(alert)).toBe('Envie uma foto em JPG ou PNG.');
      expect(zone()).not.toBeNull();
    });
  });
});
