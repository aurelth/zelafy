import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { AuthStore } from '../../core/auth/auth.store';
import { OwnPhoto } from '../../core/auth/own-photo';
import { ProfilePhotoApi } from '../../core/auth/profile-photo.api';
import { isAdmin, isProfessional } from '../../core/auth/roles';
import { toProblem } from '../../core/http/problem';
import { OwnAvatar } from '../../shared/ui/avatar/avatar';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { RemovePhoto } from '../../shared/ui/remove-photo/remove-photo';
import { IMAGE_TYPES_ACCEPTED, imageFileProblem, takeFile } from '../../shared/util/image-file';
import { Crop } from '../../shared/util/zoom-view';
import { PhotoCrop } from './photo-crop';
import { OpenedPhoto, PhotoFiles } from '../../shared/util/photo-files';

/** Os textos dos quadros aprovados em 2026-12-26. */
export const PhotoTexts = {
  professional: 'Os clientes veem esta foto no seu perfil. Use uma em que o seu rosto apareça bem.',
  client: 'Só os profissionais ligados aos seus pedidos veem esta foto.',
  admin: 'Só a equipe vê esta foto, no painel administrativo.',
  type: 'Esse arquivo não serve. Use uma foto JPG ou PNG.',
  size: 'A foto passa de 10 MB. Envie uma menor.',
  failed: 'Não conseguimos salvar a foto agora. Confira sua conexão e tente de novo.',
  takenDown: 'A equipe removeu sua foto. Envie outra em que o seu rosto apareça.',
  updated: 'Foto atualizada.',
  removed: 'Foto removida.',
} as const;

/**
 * "Foto de perfil", no alto de "Editar perfil" (quadros aprovados em 2026-12-26): pôr, trocar e tirar a própria foto.
 * É opcional: sem ela ficam as iniciais. "Salvar foto" já salva, sem depender de "Salvar alterações"; se o envio falha, a
 * foto recortada continua aqui e o botão vira "Tentar de novo". O texto diz quem vê a foto; para quem tem mais de um
 * papel vale o mais aberto.
 */
@Component({
  selector: 'zf-photo-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Notice, OwnAvatar, PhotoCrop, RemovePhoto],
  host: { class: 'block' },
  template: `
    <section
      aria-labelledby="photo-title"
      class="border-line bg-surface flex flex-col items-center gap-3.5 rounded-[18px] border px-4 py-[18px] text-center md:flex-row md:flex-wrap md:gap-5 md:p-5 md:text-left"
    >
      <zf-own-avatar class="size-24 text-[32px]" [class.opacity-45]="sending()" [iconSize]="40" />
      <div class="flex w-full min-w-0 flex-col gap-3 max-md:items-center md:flex-[1_1_300px]">
        <div class="flex flex-col gap-1">
          <h2
            id="photo-title"
            class="m-0 text-[17px] leading-[1.3] font-extrabold tracking-[-0.02em]"
          >
            Foto de perfil
          </h2>
          <p class="text-ink-muted m-0 text-sm leading-normal">{{ whoSees() }}</p>
        </div>
        @if (sending()) {
          <p role="status" class="text-ink-muted m-0 text-sm leading-[1.45] font-semibold">
            Enviando a foto…
          </p>
        } @else if (problem(); as text) {
          <zf-notice kind="error" class="text-left">{{ text }}</zf-notice>
        }
        <div class="flex flex-wrap gap-2.5 max-md:justify-center">
          <button
            #pick
            zfButton="outline"
            type="button"
            class="gap-2 px-[18px]"
            [attr.aria-busy]="sending() ? 'true' : null"
            (click)="choose()"
          >
            <zf-icon [name]="unsent() ? 'refresh' : 'camera'" [size]="18" />
            {{ label() }}
          </button>
          @if (hasPhoto() && !sending() && !unsent()) {
            <button
              type="button"
              class="text-danger h-[46px] cursor-pointer rounded-xl px-3.5 text-[15px] font-bold"
              (click)="ask()"
            >
              Remover foto
            </button>
          }
        </div>
        <input
          #file
          type="file"
          class="hidden"
          aria-label="Escolher a foto"
          [accept]="accepted"
          (change)="chosen($event)"
        />
        <span class="text-ink-muted text-xs leading-[normal] font-semibold"
          >JPG ou PNG · até 10 MB · opcional</span
        >
      </div>
      @if (told(); as text) {
        <p
          role="status"
          class="bg-verified text-on-verified m-0 flex w-full items-center gap-2 rounded-xl px-3.5 py-3 text-left text-sm font-bold"
        >
          <zf-icon name="check" [size]="18" [strokeWidth]="2.2" />
          {{ text }}
        </p>
      }
    </section>

    @if (opened(); as photo) {
      <zf-photo-crop [photo]="photo" (saved)="save(photo, $event)" (closed)="closeCrop()" />
    }
    @if (asking()) {
      <zf-remove-photo
        title="Remover sua foto?"
        [busy]="removing()"
        [failed]="removeFailed()"
        (confirmed)="remove()"
        (closed)="asking.set(false)"
        >No lugar dela voltam as iniciais do seu nome. Você pode colocar outra quando
        quiser.</zf-remove-photo
      >
    }
  `,
})
export class PhotoCard {
  private readonly auth = inject(AuthStore);
  private readonly own = inject(OwnPhoto);
  private readonly api = inject(ProfilePhotoApi);
  private readonly files = inject(PhotoFiles);
  private readonly injector = inject(Injector);

  private readonly fileInput = viewChild.required<ElementRef<HTMLInputElement>>('file');
  private readonly pickButton = viewChild.required<unknown, ElementRef<HTMLButtonElement>>('pick', {
    read: ElementRef,
  });

  protected readonly accepted = IMAGE_TYPES_ACCEPTED.join(',');

  /** A foto escolhida, aberta na janela de recorte. */
  protected readonly opened = signal<OpenedPhoto | null>(null);
  protected readonly sending = signal(false);
  /** A foto já recortada que não chegou ao servidor: "Tentar de novo" manda esta, sem recortar outra vez. */
  protected readonly unsent = signal<Blob | null>(null);
  private readonly failure = signal<string | null>(null);
  protected readonly told = signal<string | null>(null);

  protected readonly asking = signal(false);
  protected readonly removing = signal(false);
  protected readonly removeFailed = signal(false);

  protected readonly hasPhoto = computed(() => (this.auth.user()?.photoId ?? null) !== null);
  protected readonly problem = computed(
    () =>
      this.failure() ??
      (this.auth.user()?.photoRemovedByTeam === true ? PhotoTexts.takenDown : null),
  );
  protected readonly label = computed(() => {
    if (this.unsent() !== null) {
      return 'Tentar de novo';
    }
    return this.hasPhoto() ? 'Trocar foto' : 'Adicionar foto';
  });
  protected readonly whoSees = computed(() => {
    const roles = this.auth.user()?.roles;
    if (isProfessional(roles)) {
      return PhotoTexts.professional;
    }
    return isAdmin(roles) && roles?.includes('client') !== true
      ? PhotoTexts.admin
      : PhotoTexts.client;
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.closeCrop();
    });
  }

  protected choose(): void {
    if (this.sending()) {
      return;
    }
    const unsent = this.unsent();
    if (unsent !== null) {
      void this.send(unsent);
      return;
    }
    this.fileInput().nativeElement.click();
  }

  protected async chosen(event: Event): Promise<void> {
    const file = takeFile(event);
    if (file === null) {
      return;
    }
    this.told.set(null);
    this.failure.set(null);
    const problem = imageFileProblem(file);
    if (problem !== null) {
      this.failure.set(PhotoTexts[problem]);
      return;
    }
    try {
      this.opened.set(await this.files.open(file));
    } catch {
      this.failure.set(PhotoTexts.type);
    }
  }

  protected closeCrop(): void {
    const photo = this.opened();
    if (photo !== null) {
      this.opened.set(null);
      this.files.close(photo);
    }
  }

  protected async save(photo: OpenedPhoto, crop: Crop): Promise<void> {
    try {
      const cropped = await this.files.crop(photo, crop);
      this.closeCrop();
      await this.send(cropped);
    } catch {
      this.closeCrop();
      this.failure.set(PhotoTexts.type);
    }
  }

  private async send(photo: Blob): Promise<void> {
    this.sending.set(true);
    this.failure.set(null);
    this.unsent.set(null);
    try {
      const user = await this.api.set(photo);
      this.own.use(user.photoId, photo);
      this.auth.setUser(user);
      this.told.set(PhotoTexts.updated);
    } catch (error: unknown) {
      // 400 é a própria foto que não serve: tentar a mesma de novo não adianta. O resto pode dar certo depois.
      if (toProblem(error).status === 400) {
        this.failure.set(PhotoTexts.type);
      } else {
        this.unsent.set(photo);
        this.failure.set(PhotoTexts.failed);
      }
    } finally {
      this.sending.set(false);
    }
  }

  protected ask(): void {
    this.told.set(null);
    this.removeFailed.set(false);
    this.asking.set(true);
  }

  protected async remove(): Promise<void> {
    if (this.removing()) {
      return;
    }
    this.removing.set(true);
    this.removeFailed.set(false);
    try {
      this.auth.setUser(await this.api.remove());
      this.asking.set(false);
      this.failure.set(null);
      this.told.set(PhotoTexts.removed);
      // O botão "Remover foto" sumiu: sem isto o foco se perderia no começo da página.
      afterNextRender(
        () => {
          this.pickButton().nativeElement.focus();
        },
        { injector: this.injector },
      );
    } catch {
      this.removeFailed.set(true);
    } finally {
      this.removing.set(false);
    }
  }
}
