import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { isProfessional } from '../../core/auth/roles';
import { cityLabels, onlyInSantaCatarina } from '../../core/catalog/catalog-texts';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { Problem, toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { CheckList, CheckOption } from '../../shared/ui/check-list/check-list';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { TextArea } from '../../shared/ui/text-area/text-area';
import { onlyOptions } from '../../shared/util/selection';
import { ABOUT_MAX_LENGTH } from './atender-catalog';
import { ProfessionalProfileApi } from './professional-profile.api';
import { ProfessionalProfile } from './professional-profile.models';
import { ServicePicker } from './service-picker';

type Phase = 'loading' | 'ready' | 'failed';
type FieldProblem = 'empty' | 'invalid';

/** O passo 2 e o Perfil, para onde "Continuar" leva conforme a verificação (ver `nextStep`). */
const DOCUMENTS_STEP = '/atender/documentos';
const PROFILE = '/perfil';

/**
 * "Atender pelo Zelafy", passo 1 de 2 (desenho aprovado em 2026-12-15): os serviços, as cidades e a descrição do
 * profissional. O que há para escolher vem do catálogo que o Admin mantém (2026-12-26): sem ele a tela não abre.
 * Quem salva pela primeira vez passa a ser profissional (a API dá o papel); quem já é abre a tela com o que guardou
 * e pode mudar.
 *
 * Ao salvar, a sessão é renovada (o token novo leva o papel) e o perfil de quem entrou é lido de novo, para o
 * Perfil já mostrar "Profissional". "Continuar" segue para o passo 2 (documentos) quando ainda faltam documentos
 * ou a equipe pediu ajuste; com a verificação em análise ou aprovada os documentos não mudam mais e ele volta ao
 * Perfil, onde está o estado.
 */
@Component({
  selector: 'zf-atender-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    CheckList,
    Icon,
    Notice,
    RouterLink,
    ServicePicker,
    SiteFooter,
    SiteHeader,
    TextArea,
  ],
  host: { class: 'flex min-h-dvh flex-col' },
  template: `
    <zf-site-header />
    <main
      class="mx-auto flex w-full max-w-[768px] flex-1 flex-col px-5 pt-3 pb-6 md:px-6 md:pt-12 md:pb-16"
    >
      <div class="flex items-center gap-3 md:flex-col md:items-start md:gap-5">
        <a
          zfButton="square"
          routerLink="/perfil"
          aria-label="Voltar para o Perfil"
          class="md:hidden"
        >
          <zf-icon name="chevron-left" />
        </a>
        <a
          routerLink="/perfil"
          aria-label="Voltar para o Perfil"
          class="text-ink-muted hover:text-ink hidden items-center gap-1 text-sm leading-[normal] font-bold md:inline-flex"
        >
          <zf-icon name="chevron-left" [size]="18" />
          Perfil
        </a>
        <h1 class="m-0 text-[22px] leading-[1.15] md:text-4xl md:leading-[1.1]">
          Atender pelo Zelafy
        </h1>
      </div>

      <div class="mt-4 md:mt-5">
        @switch (phase()) {
          @case ('ready') {
            <form class="flex flex-col gap-[18px] md:gap-5" novalidate (submit)="submit($event)">
              <div class="flex flex-col gap-2">
                <div class="flex gap-1.5" aria-hidden="true">
                  <span class="bg-brand h-1.5 flex-1 rounded-[3px]"></span>
                  <span class="bg-line h-1.5 flex-1 rounded-[3px]"></span>
                </div>
                <span class="text-ink-muted text-[13px] leading-[normal] font-bold">
                  <span class="md:hidden">Passo 1 de 2 · serviços e cidades</span>
                  <span class="hidden md:inline">Passo 1 de 2 · seus serviços e cidades</span>
                </span>
              </div>

              <div class="mt-1.5 flex flex-col gap-7 md:mt-2 md:gap-8">
                <div class="flex flex-col gap-3">
                  <div class="flex flex-col gap-1.5">
                    <h2 id="services-title" class="m-0 text-xl leading-[normal] tracking-[-0.02em]">
                      Que serviços você faz?
                    </h2>
                    <p id="services-hint" class="text-ink-muted m-0 text-sm leading-[normal]">
                      Escolha um ou mais. Você pode mudar depois.
                    </p>
                  </div>
                  <zf-service-picker
                    labelledBy="services-title"
                    [describedBy]="
                      servicesProblem() ? 'services-hint services-problem' : 'services-hint'
                    "
                    [categories]="catalog.categories()"
                    [value]="services()"
                    (valueChange)="chooseServices($event)"
                  />
                  @if (servicesText(); as text) {
                    <zf-notice id="services-problem" kind="error">{{ text }}</zf-notice>
                  }
                </div>

                <div class="flex flex-col gap-3">
                  <div class="flex flex-col gap-1.5">
                    <h2 id="cities-title" class="m-0 text-xl leading-[normal] tracking-[-0.02em]">
                      Onde você atende?
                    </h2>
                    <p id="cities-hint" class="text-ink-muted m-0 text-sm leading-[normal]">
                      {{ citiesHint() }}
                    </p>
                  </div>
                  <zf-check-list
                    labelledBy="cities-title"
                    [describedBy]="citiesProblem() ? 'cities-hint cities-problem' : 'cities-hint'"
                    [options]="cityOptions()"
                    [value]="cities()"
                    (valueChange)="chooseCities($event)"
                  />
                  @if (citiesText(); as text) {
                    <zf-notice id="cities-problem" kind="error">{{ text }}</zf-notice>
                  }
                </div>

                <div class="flex flex-col gap-3">
                  <div class="flex flex-col gap-1.5">
                    <h2 class="m-0 text-xl leading-[normal] tracking-[-0.02em]">Sobre você</h2>
                    <p class="text-ink-muted m-0 text-sm leading-[normal]">
                      Opcional. Conte há quanto tempo trabalha e o que faz de melhor.
                    </p>
                  </div>
                  <zf-text-area
                    label="Descrição"
                    placeholder="Ex.: 8 anos de experiência em instalação e manutenção de ar-condicionado."
                    [maxlength]="aboutMaxLength"
                    [invalid]="aboutProblem() !== null"
                    [describedBy]="aboutProblem() === null ? null : 'about-problem'"
                    [value]="about()"
                    (valueChange)="writeAbout($event)"
                  />
                  @if (aboutText(); as text) {
                    <zf-notice id="about-problem" kind="error">{{ text }}</zf-notice>
                  }
                </div>
              </div>

              @if (failed()) {
                <zf-notice kind="error">
                  Não conseguimos salvar agora. Confira sua conexão e tente de novo.
                </zf-notice>
              }

              <div class="flex flex-col gap-2.5 md:mt-2 md:flex-row md:gap-3">
                <button
                  zfButton
                  type="submit"
                  class="h-14 rounded-[14px] font-extrabold md:w-auto md:px-7"
                  [attr.aria-busy]="busy() || null"
                >
                  Continuar
                </button>
                <a
                  zfButton="outline"
                  routerLink="/perfil"
                  class="hidden h-14 rounded-[14px] text-base md:flex md:w-auto md:px-7"
                >
                  Voltar
                </a>
              </div>
            </form>
          }
          @case ('loading') {
            <p role="status" class="text-ink-muted m-0 text-[15px] leading-[normal]">
              Carregando seus dados…
            </p>
          }
          @default {
            <zf-notice kind="error">Não deu para carregar seus dados agora.</zf-notice>
          }
        }
      </div>
    </main>
    <zf-site-footer />
  `,
})
export class AtenderPage {
  private readonly auth = inject(AuthStore);
  private readonly api = inject(ProfessionalProfileApi);
  private readonly router = inject(Router);

  protected readonly catalog = inject(CatalogStore);

  protected readonly cityOptions = computed<readonly CheckOption[]>(() => {
    const cities = this.catalog.cities();
    const labels = cityLabels(cities);
    return cities.map((city, index) => ({ value: city.code, label: labels[index] }));
  });
  protected readonly citiesHint = computed(() =>
    onlyInSantaCatarina(this.catalog.cities())
      ? 'Começamos por estas cidades de Santa Catarina.'
      : 'Começamos por estas cidades.',
  );
  protected readonly aboutMaxLength = ABOUT_MAX_LENGTH;

  protected readonly phase = signal<Phase>('loading');
  protected readonly services = signal<readonly string[]>([]);
  protected readonly cities = signal<readonly string[]>([]);
  protected readonly about = signal('');

  protected readonly servicesProblem = signal<FieldProblem | null>(null);
  protected readonly citiesProblem = signal<FieldProblem | null>(null);
  protected readonly aboutProblem = signal<FieldProblem | null>(null);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);

  protected readonly servicesText = computed(() => {
    switch (this.servicesProblem()) {
      case 'empty':
        return 'Escolha pelo menos um serviço para continuar.';
      case 'invalid':
        return 'Confira os serviços escolhidos e tente de novo.';
      default:
        return null;
    }
  });

  protected readonly citiesText = computed(() => {
    switch (this.citiesProblem()) {
      case 'empty':
        return 'Escolha pelo menos uma cidade para continuar.';
      case 'invalid':
        return 'Confira as cidades escolhidas e tente de novo.';
      default:
        return null;
    }
  });

  protected readonly aboutText = computed(() =>
    this.aboutProblem() === null
      ? null
      : `Confira a descrição: ela aceita só texto, com até ${ABOUT_MAX_LENGTH} caracteres.`,
  );

  constructor() {
    void this.start();
  }

  protected chooseServices(codes: readonly string[]): void {
    this.services.set(codes);
    this.servicesProblem.set(null);
  }

  protected chooseCities(codes: readonly string[]): void {
    this.cities.set(codes);
    this.citiesProblem.set(null);
  }

  protected writeAbout(text: string): void {
    this.about.set(text);
    this.aboutProblem.set(null);
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }
    this.failed.set(false);
    this.aboutProblem.set(null);
    this.servicesProblem.set(this.services().length === 0 ? 'empty' : null);
    this.citiesProblem.set(this.cities().length === 0 ? 'empty' : null);
    if (this.servicesProblem() !== null || this.citiesProblem() !== null) {
      return;
    }

    this.busy.set(true);
    try {
      const saved = await this.api.save({
        services: this.services(),
        cities: this.cities(),
        about: this.about(),
      });
      await this.finish(saved);
    } catch (error: unknown) {
      this.showProblem(toProblem(error));
    } finally {
      this.busy.set(false);
    }
  }

  /**
   * Abre a tela: quem já é profissional (a API manda o papel) vê o que guardou; os demais, a tela em branco. Sem
   * saber quem é a pessoa, não há o que mostrar.
   */
  private async start(): Promise<void> {
    if (!this.auth.user()) {
      await this.auth.loadUser();
    }
    const user = this.auth.user();
    if (!user || !(await this.catalog.load())) {
      this.phase.set('failed');
      return;
    }
    if (!isProfessional(user.roles)) {
      this.phase.set('ready');
      return;
    }
    try {
      this.fill(await this.api.get());
      this.phase.set('ready');
    } catch (error: unknown) {
      // 404: tem o papel (escolheu "Profissional" no cadastro), mas ainda não salvou o passo 1.
      this.phase.set(toProblem(error).status === 404 ? 'ready' : 'failed');
    }
  }

  private fill(profile: ProfessionalProfile): void {
    this.services.set(
      onlyOptions(
        this.catalog
          .categories()
          .flatMap(({ services }) => services.map((service) => service.code)),
        profile.services,
      ),
    );
    this.cities.set(
      onlyOptions(
        this.catalog.cities().map((city) => city.code),
        profile.cities,
      ),
    );
    this.about.set(profile.about);
  }

  /** O perfil foi salvo: o token novo leva o papel e a pessoa já aparece como profissional no Perfil. */
  private async finish(saved: ProfessionalProfile): Promise<void> {
    if ((await this.auth.renewSession()) === 'invalid') {
      await this.auth.expireSession();
      return;
    }
    await this.auth.loadUser();
    const status = saved.verification.status;
    await this.router.navigateByUrl(
      status === 'in-review' || status === 'approved' ? PROFILE : DOCUMENTS_STEP,
    );
  }

  private showProblem(problem: Problem): void {
    const fields = problem.status === 400 ? problem.errors : {};
    this.servicesProblem.set('Services' in fields ? 'invalid' : null);
    this.citiesProblem.set('Cities' in fields ? 'invalid' : null);
    this.aboutProblem.set('About' in fields ? 'invalid' : null);
    const known = 'Services' in fields || 'Cities' in fields || 'About' in fields;
    this.failed.set(!known);
  }
}
