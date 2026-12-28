import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../../core/auth/auth.store';
import { Button } from '../../../shared/ui/button/button';
import { Icon } from '../../../shared/ui/icon/icon';
import { Notice } from '../../../shared/ui/notice/notice';
import { moveAmongTabs } from '../../../shared/util/tab-keys';
import { AdminShell } from '../verification/admin-shell';
import { AdminWho } from '../verification/verification-parts';
import { AdminCity } from './admin-catalog.models';
import { CATALOG_TABS, CatalogDesk, CatalogTab } from './catalog-desk';
import { CategoryForm } from './category-form';
import { CategoryList } from './category-list';
import { CityList } from './city-list';
import { CityWindow } from './city-window';
import { CommonQuestions } from './common-questions';
import { ConfirmWindow } from './confirm-window';
import { QuestionWindow } from './question-window';
import { ServiceForm } from './service-form';

const TABS: readonly { readonly tab: CatalogTab; readonly label: string }[] = [
  { tab: 'services', label: 'Serviços' },
  { tab: 'questions', label: 'Perguntas para todos' },
  { tab: 'cities', label: 'Cidades' },
];
const ORDER = TABS.map(({ tab }) => tab);

/**
 * "Serviços e cidades" do painel (desenho aprovado em 2026-12-26): três abas. Nos serviços, a lista e o formulário ficam
 * lado a lado no computador; no celular são duas telas, e o endereço diz qual delas está aberta.
 */
@Component({
  selector: 'zf-catalog-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AdminShell,
    AdminWho,
    Button,
    CategoryForm,
    CategoryList,
    CityList,
    CityWindow,
    CommonQuestions,
    ConfirmWindow,
    Icon,
    NgTemplateOutlet,
    Notice,
    QuestionWindow,
    RouterLink,
    ServiceForm,
  ],
  providers: [CatalogDesk],
  template: `
    <zf-admin-shell place="services" [topBar]="desk.isWide()" (signOut)="auth.signOut()">
      @if (formOnly()) {
        <button
          type="button"
          zfButton="square"
          aria-label="Voltar para a lista"
          (click)="leaveForm()"
        >
          <zf-icon name="chevron-left" />
        </button>
        <h1 class="sr-only">Serviços e cidades</h1>
        <ng-container [ngTemplateOutlet]="messages" />
        <ng-container [ngTemplateOutlet]="form" />
      } @else {
        @if (desk.isWide()) {
          <div class="flex flex-wrap items-center justify-between gap-3">
            <div class="flex flex-col gap-1">
              <span class="text-ink-muted text-sm">Painel administrativo</span>
              <h1 class="m-0 text-[32px]">Serviços e cidades</h1>
            </div>
            <zf-admin-who />
          </div>
        } @else {
          <div class="flex items-center gap-3">
            <a zfButton="square" routerLink="/admin" aria-label="Voltar para a Verificação">
              <zf-icon name="chevron-left" />
            </a>
            <h1 class="m-0 text-[22px] leading-[1.15]">Serviços e cidades</h1>
          </div>
        }

        <div role="tablist" aria-label="O que ver" class="flex flex-wrap gap-1.5 md:gap-2">
          @for (item of tabs; track item.tab) {
            <button
              type="button"
              role="tab"
              class="h-11 cursor-pointer rounded-[22px] border px-3 text-[13px] font-bold whitespace-nowrap md:px-[18px] md:text-sm"
              [id]="'tab-' + params[item.tab]"
              [class]="
                desk.tab() === item.tab
                  ? 'bg-brand border-brand text-on-brand'
                  : 'bg-surface border-line text-ink'
              "
              [attr.aria-selected]="desk.tab() === item.tab"
              [attr.tabindex]="desk.tab() === item.tab ? 0 : -1"
              (click)="desk.selectTab(item.tab)"
              (keydown)="onTabKey($event)"
            >
              {{ item.label }}
            </button>
          }
        </div>
        <ng-container [ngTemplateOutlet]="messages" />

        <div role="tabpanel" [attr.aria-labelledby]="'tab-' + params[desk.tab()]">
          @switch (desk.phase()) {
            @case ('loading') {
              <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando o catálogo…</p>
            }
            @case ('failed') {
              <div class="flex flex-col items-start gap-3">
                <zf-notice kind="error"
                  >Não foi possível carregar o catálogo agora. Confira a conexão e tente de
                  novo.</zf-notice
                >
                <button type="button" zfButton="outline" (click)="desk.load()">
                  Tentar de novo
                </button>
              </div>
            }
            @default {
              @switch (desk.tab()) {
                @case ('questions') {
                  <zf-common-questions />
                }
                @case ('cities') {
                  <zf-city-list />
                }
                @default {
                  <div class="flex flex-wrap items-start gap-6">
                    <zf-category-list class="min-w-0 flex-[1_1_360px] md:max-w-[440px]" />
                    @if (desk.isWide()) {
                      <section
                        aria-label="Formulário"
                        class="border-line bg-surface min-w-0 flex-[1_1_440px] rounded-[18px] border p-6"
                      >
                        <ng-container [ngTemplateOutlet]="form" />
                      </section>
                    }
                  </div>
                }
              }
            }
          }
        </div>
      }
    </zf-admin-shell>

    <ng-template #messages>
      @if (desk.notice(); as text) {
        <p
          role="status"
          class="bg-verified text-on-verified m-0 rounded-xl px-4 py-3 text-sm font-bold"
        >
          {{ text }}
        </p>
      }
      @if (desk.problem(); as text) {
        <zf-notice kind="error">{{ text }}</zf-notice>
      }
    </ng-template>

    <ng-template #form>
      @switch (desk.selection()?.kind) {
        @case ('category') {
          <zf-category-form />
        }
        @case ('service') {
          <zf-service-form />
        }
        @default {
          <p class="text-ink-muted m-0 text-[15px] leading-normal">
            Escolha um serviço da lista para ver e mudar as perguntas dele.
          </p>
        }
      }
    </ng-template>

    @if (desk.question()) {
      <zf-question-window />
    }
    @if (desk.searchingCity()) {
      <zf-city-window />
    }
    @if (desk.turnOff(); as asked) {
      <zf-confirm-window
        keep="Manter ligado"
        confirm="Desligar"
        [title]="asked.title"
        [text]="asked.text"
        [busy]="desk.busy()"
        (kept)="desk.turnOff.set(null)"
        (confirmed)="desk.confirmTurnOff()"
      />
    }
    @if (desk.opening(); as city) {
      <zf-confirm-window
        keep="Cancelar"
        confirm="Ligar e avisar"
        [title]="'Ligar ' + city.name + '?'"
        [text]="openingText(city)"
        [busy]="desk.busy()"
        (kept)="desk.opening.set(null)"
        (confirmed)="desk.confirmOpening()"
      >
        <div class="bg-surface-soft flex flex-col gap-1.5 rounded-[14px] px-4 py-3.5">
          <span class="text-ink-muted text-xs font-bold">{{
            city.waiting === 1 ? 'O SMS que ela recebe' : 'O SMS que elas recebem'
          }}</span>
          <span class="text-[15px] leading-normal">{{ city.openingText }}</span>
        </div>
      </zf-confirm-window>
    }
    @if (desk.discarding(); as answer) {
      <zf-confirm-window
        title="Descartar o que você mudou?"
        text="O que você escreveu ainda não foi salvo."
        keep="Continuar editando"
        confirm="Descartar"
        (kept)="answer(false)"
        (confirmed)="answer(true)"
      />
    }
  `,
})
export class CatalogPage {
  protected readonly desk = inject(CatalogDesk);
  protected readonly auth = inject(AuthStore);
  protected readonly tabs = TABS;
  protected readonly params = CATALOG_TABS;

  /** No celular, o formulário aberto toma o lugar da lista. */
  protected readonly formOnly = computed(
    () => !this.desk.isWide() && this.desk.selection() !== null,
  );

  protected openingText({ waiting }: AdminCity): string {
    return waiting === 1
      ? '1 pessoa está na lista de espera. Ela recebe um SMS, uma vez só.'
      : `${waiting} pessoas estão na lista de espera. Cada uma recebe um SMS, uma vez só.`;
  }

  /** A guarda da rota pergunta isto antes de sair da tela. */
  canLeave(): Promise<boolean> {
    return this.desk.canLeave();
  }

  protected async leaveForm(): Promise<void> {
    if (await this.desk.canLeave()) {
      await this.desk.close();
    }
  }

  protected onTabKey(event: KeyboardEvent): void {
    const next = moveAmongTabs(event, ORDER, this.desk.tab());
    if (next !== null) {
      void this.desk.selectTab(next);
    }
  }
}
