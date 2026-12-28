import { Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { ProblemCodes, toProblem } from '../../../core/http/problem';
import { mediaQuery, WIDE_QUERY } from '../../../shared/util/media-query';
import { AdminCatalogApi } from './admin-catalog.api';
import {
  AdminCatalog,
  AdminCategory,
  AdminCity,
  AdminService,
  CategoryInput,
  LIMITS,
  Municipality,
  QuestionDraft,
  ServiceInput,
} from './admin-catalog.models';
import { AdminCatalogStore } from './admin-catalog.store';

export type CatalogTab = 'services' | 'questions' | 'cities';

/** O que vai em `?aba=` para cada aba. */
export const CATALOG_TABS: Readonly<Record<CatalogTab, string>> = {
  services: 'servicos',
  questions: 'perguntas',
  cities: 'cidades',
};

/** O que está aberto ao lado da lista: uma categoria ou um serviço, existente (`code`) ou novo (`code` nulo). */
export type Selection =
  | { readonly kind: 'category'; readonly code: string | null }
  | { readonly kind: 'service'; readonly category: string; readonly code: string | null };

/** A pergunta aberta na janela: de que lista ela é e o lugar dela (nulo se é nova). */
export interface OpenQuestion {
  readonly list: 'service' | 'common';
  readonly index: number | null;
  readonly draft: QuestionDraft;
}

/** O que a janela de confirmação pergunta antes de desligar algo. */
export interface TurnOff {
  readonly title: string;
  readonly text: string;
  readonly change: () => Promise<AdminCatalog>;
}

const NEW_CATEGORY: CategoryInput = { name: '', description: '', icon: 'leaf' };
const NEW_SERVICE: ServiceInput = { name: '', questions: [] };
export const NEW_QUESTION: QuestionDraft = {
  text: '',
  kind: 'one',
  required: true,
  options: ['', ''],
};

const TRY_AGAIN = 'Não deu para salvar agora. Confira a conexão e tente de novo.';
const NAME_SIZE = `Escreva o nome, com ${LIMITS.nameMin} a ${LIMITS.nameMax} letras.`;
const RUNNING_ORDERS = 'Os pedidos em andamento continuam';
const KEPT = 'a escolha dos profissionais fica guardada: é só ligar de novo.';

const tabOf = (param: string | null): CatalogTab =>
  (Object.keys(CATALOG_TABS) as CatalogTab[]).find((tab) => CATALOG_TABS[tab] === param) ??
  'services';

/**
 * O que a tela "Serviços e cidades" sabe e faz, fora do desenho. A aba e o que está aberto vêm do endereço, então o
 * "voltar" do celular volta para a lista. O que a pessoa escreve fica num rascunho até "Salvar"; ligar, desligar e mudar
 * de lugar valem na hora. O que a tela mostra é sempre o catálogo que o servidor devolveu. Uma instância por tela.
 */
@Injectable()
export class CatalogDesk {
  private readonly api = inject(AdminCatalogApi);
  private readonly store = inject(AdminCatalogStore);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly isWide = mediaQuery(WIDE_QUERY);
  readonly phase = this.store.phase;
  readonly categories = computed(() => this.store.catalog()?.categories ?? []);
  readonly commonQuestions = computed(() => this.store.catalog()?.commonQuestions ?? []);
  readonly cities = computed(() => this.store.catalog()?.cities ?? []);

  private readonly params = signal<ParamMap | null>(null);
  readonly tab = computed(() => tabOf(this.params()?.get('aba') ?? null));
  /** O que está aberto; nulo também quando o endereço aponta para algo que não existe. */
  readonly selection = computed(() => this.selectionOf(this.params()));
  /** A categoria com a lista de serviços à mostra. */
  readonly expanded = signal<string | null>(null);

  // O rascunho do formulário aberto.
  readonly categoryDraft = signal<CategoryInput>(NEW_CATEGORY);
  readonly serviceDraft = signal<ServiceInput>(NEW_SERVICE);
  private readonly baseline = signal('');
  readonly dirty = computed(() => this.selection() !== null && this.snapshot() !== this.baseline());

  readonly busy = signal(false);
  readonly nameError = signal<string | null>(null);
  readonly descriptionError = signal<string | null>(null);
  readonly formError = signal<string | null>(null);
  /** O que acabou de dar certo, e o que não deu fora de um formulário. */
  readonly notice = signal<string | null>(null);
  readonly problem = signal<string | null>(null);

  // As janelas.
  readonly question = signal<OpenQuestion | null>(null);
  readonly questionError = signal<string | null>(null);
  readonly turnOff = signal<TurnOff | null>(null);
  readonly searchingCity = signal(false);
  /** A cidade que vai ser ligada e tem gente na lista de espera: a tela confirma antes de mandar os SMS. */
  readonly opening = signal<AdminCity | null>(null);
  /** A janela "Descartar o que você mudou?" está aberta enquanto houver alguém esperando a resposta. */
  readonly discarding = signal<((leave: boolean) => void) | null>(null);

  constructor() {
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((params) => {
      this.params.set(params);
      this.notice.set(null);
      this.problem.set(null);
      this.openDraft();
      this.openFirst();
    });
    void this.load();
  }

  async load(): Promise<void> {
    await this.store.load();
    this.openDraft();
    this.openFirst();
  }

  // ---- O endereço ---------------------------------------------------------------------------------------------

  async selectTab(tab: CatalogTab): Promise<void> {
    await this.go({ aba: tab === 'services' ? null : CATALOG_TABS[tab] });
  }

  async openCategory(code: string): Promise<void> {
    await this.go({ categoria: code });
  }

  async openService(code: string): Promise<void> {
    await this.go({ servico: code });
  }

  async newCategory(): Promise<void> {
    await this.go({ novo: 'categoria' });
  }

  async newService(category: string): Promise<void> {
    await this.go({ novo: 'servico', categoria: category });
  }

  /** Fecha o formulário e volta à lista, sem guardar o rascunho. */
  async close(): Promise<void> {
    this.resetDraft();
    await this.navigate({ aba: null }, false);
  }

  toggleExpanded(code: string): void {
    this.expanded.update((open) => (open === code ? null : code));
  }

  /** Pode sair do que está aberto? Com algo por salvar, pergunta antes. */
  canLeave(): Promise<boolean> {
    if (!this.dirty()) {
      return Promise.resolve(true);
    }
    return new Promise((resolve) => {
      this.discarding.set((leave) => {
        this.discarding.set(null);
        if (leave) {
          this.resetDraft();
        }
        resolve(leave);
      });
    });
  }

  private async go(params: Record<string, string | null>): Promise<void> {
    if (await this.canLeave()) {
      await this.navigate(params, false);
    }
  }

  /** O endereço inteiro é trocado: abrir uma coisa fecha a outra. */
  private navigate(
    queryParams: Record<string, string | null>,
    replaceUrl: boolean,
  ): Promise<boolean> {
    return this.router.navigate([], { relativeTo: this.route, queryParams, replaceUrl });
  }

  /** No computador há sempre algo aberto ao lado da lista: sem escolha no endereço, o primeiro serviço. */
  private openFirst(): void {
    const params = this.params();
    const first = this.categories().at(0)?.services.at(0);
    if (
      this.isWide() &&
      first !== undefined &&
      this.tab() === 'services' &&
      params?.has('categoria') === false &&
      !params.has('servico') &&
      !params.has('novo')
    ) {
      void this.navigate({ servico: first.code }, true);
    }
  }

  private selectionOf(params: ParamMap | null): Selection | null {
    if (params === null || this.tab() !== 'services') {
      return null;
    }
    const category = this.categories().find(({ code }) => code === params.get('categoria'));
    if (params.get('novo') === 'categoria') {
      return { kind: 'category', code: null };
    }
    if (params.get('novo') === 'servico') {
      return category ? { kind: 'service', category: category.code, code: null } : null;
    }
    if (category) {
      return { kind: 'category', code: category.code };
    }
    const owner = this.ownerOf(params.get('servico'));
    return owner && { kind: 'service', category: owner.code, code: params.get('servico') };
  }

  private ownerOf(service: string | null): AdminCategory | null {
    return (
      this.categories().find(({ services }) => services.some(({ code }) => code === service)) ??
      null
    );
  }

  // ---- O rascunho ---------------------------------------------------------------------------------------------

  /** A categoria do que está aberto (a própria, ou a dona do serviço); nulo em uma categoria nova. */
  readonly openCategoryData = computed<AdminCategory | null>(() => {
    const open = this.selection();
    const code = open?.kind === 'service' ? open.category : open?.code;
    return this.categories().find((category) => category.code === code) ?? null;
  });

  readonly openServiceData = computed<AdminService | null>(() => {
    const open = this.selection();
    if (open?.kind !== 'service') {
      return null;
    }
    return this.openCategoryData()?.services.find(({ code }) => code === open.code) ?? null;
  });

  private snapshot(): string {
    return JSON.stringify(
      this.selection()?.kind === 'category' ? this.categoryDraft() : this.serviceDraft(),
    );
  }

  /** Começa o rascunho do que está aberto a partir do que está guardado, e mostra os serviços da categoria. */
  private openDraft(): void {
    this.resetDraft();
    const category = this.openCategoryData();
    if (category !== null) {
      this.expanded.set(category.code);
    }
  }

  private resetDraft(): void {
    const open = this.selection();
    const category = this.openCategoryData();
    const service = this.openServiceData();
    this.categoryDraft.set(
      open?.kind === 'category' && category
        ? { name: category.name, description: category.description, icon: category.icon }
        : NEW_CATEGORY,
    );
    this.serviceDraft.set(
      service ? { name: service.name, questions: service.questions } : NEW_SERVICE,
    );
    this.baseline.set(this.snapshot());
    this.nameError.set(null);
    this.descriptionError.set(null);
    this.formError.set(null);
  }

  writeCategory(change: Partial<CategoryInput>): void {
    this.categoryDraft.update((draft) => ({ ...draft, ...change }));
    this.nameError.set(null);
    this.descriptionError.set(null);
  }

  writeServiceName(name: string): void {
    this.serviceDraft.update((draft) => ({ ...draft, name }));
    this.nameError.set(null);
  }

  /** Sobe uma pergunta do serviço uma casa. */
  raiseQuestion(index: number): void {
    this.serviceDraft.update((draft) => {
      const questions = [...draft.questions];
      questions.splice(index - 1, 0, ...questions.splice(index, 1));
      return { ...draft, questions };
    });
  }

  // ---- Salvar -------------------------------------------------------------------------------------------------

  async saveCategory(): Promise<void> {
    const open = this.selection();
    const draft = this.categoryDraft();
    if (open?.kind !== 'category' || this.busy()) {
      return;
    }
    const nameOk = this.checkName(draft.name);
    this.descriptionError.set(
      draft.description.trim() === '' ? 'Escreva a descrição que vai no cartão da Home.' : null,
    );
    if (!nameOk || this.descriptionError() !== null) {
      return;
    }
    const { code } = open;
    const saved = await this.save(() =>
      code === null ? this.api.createCategory(draft) : this.api.updateCategory(code, draft),
    );
    // Uma categoria nova entra no fim da lista.
    await this.afterSaving(saved, 'Categoria salva.', {
      categoria: code ?? saved?.categories.at(-1)?.code,
    });
  }

  async saveService(): Promise<void> {
    const open = this.selection();
    const draft = this.serviceDraft();
    if (open?.kind !== 'service' || this.busy() || !this.checkName(draft.name)) {
      return;
    }
    const { code, category } = open;
    const saved = await this.save(() =>
      code === null ? this.api.createService(category, draft) : this.api.updateService(code, draft),
    );
    const owner = saved?.categories.find((item) => item.code === category);
    await this.afterSaving(saved, 'Serviço salvo.', {
      servico: code ?? owner?.services.at(-1)?.code,
    });
  }

  private checkName(name: string): boolean {
    this.nameError.set(name.trim().length < LIMITS.nameMin ? NAME_SIZE : null);
    return this.nameError() === null;
  }

  private async save(call: () => Promise<AdminCatalog>): Promise<AdminCatalog | null> {
    this.busy.set(true);
    this.formError.set(null);
    try {
      return await call();
    } catch (error: unknown) {
      this.showFormProblem(toProblem(error).code);
      return null;
    } finally {
      this.busy.set(false);
    }
  }

  /** Salvou: no computador o item continua aberto; no celular, volta à lista. */
  private async afterSaving(
    saved: AdminCatalog | null,
    notice: string,
    item: Record<string, string | undefined>,
  ): Promise<void> {
    if (saved === null) {
      return;
    }
    this.store.set(saved);
    this.openDraft();
    const params = Object.fromEntries(
      Object.entries(item).map(([key, code]) => [key, this.isWide() ? (code ?? null) : null]),
    );
    await this.navigate(params, true);
    this.notice.set(notice);
  }

  private showFormProblem(code: string): void {
    switch (code) {
      case ProblemCodes.categoryNameTaken:
        this.nameError.set('Já existe uma categoria com esse nome.');
        break;
      case ProblemCodes.serviceNameTaken:
        this.nameError.set('Já existe um serviço com esse nome nesta categoria.');
        break;
      case ProblemCodes.categoryNameInvalid:
      case ProblemCodes.serviceNameInvalid:
        this.nameError.set(NAME_SIZE);
        break;
      case ProblemCodes.categoryDescriptionInvalid:
        this.descriptionError.set(`Escreva só texto, com até ${LIMITS.descriptionMax} letras.`);
        break;
      default:
        this.formError.set(TRY_AGAIN);
    }
  }

  // ---- O que vale na hora: ligar, desligar e mudar de lugar ---------------------------------------------------

  /** Troca o catálogo pelo que o servidor devolver. Diz se deu certo; se não, o aviso fica na tela. */
  private async change(
    call: () => Promise<AdminCatalog>,
    notice: string | null = null,
  ): Promise<boolean> {
    if (this.busy()) {
      return false;
    }
    this.busy.set(true);
    this.notice.set(null);
    this.problem.set(null);
    try {
      this.store.set(await call());
      this.notice.set(notice);
      return true;
    } catch {
      this.problem.set(TRY_AGAIN);
      return false;
    } finally {
      this.busy.set(false);
    }
  }

  async flipCategory(category: AdminCategory): Promise<void> {
    const { code, name } = category;
    if (!category.active && !category.services.some((service) => service.active)) {
      this.notice.set(null);
      this.problem.set(`Para ligar ${name}, ligue antes um serviço dentro dela.`);
      return;
    }
    const change = (): Promise<AdminCatalog> => this.api.setCategoryActive(code, !category.active);
    if (category.active && category.professionals > 0) {
      this.turnOff.set({
        title: `Desligar ${name}?`,
        text: `A categoria some da Home e dos pedidos novos. ${RUNNING_ORDERS}, e ${KEPT}`,
        change,
      });
      return;
    }
    await this.change(change);
  }

  async flipService(category: AdminCategory, service: AdminService): Promise<void> {
    const change = (): Promise<AdminCatalog> =>
      this.api.setServiceActive(service.code, !service.active);
    const active = category.services.filter((item) => item.active);
    if (category.active && service.active && active.length === 1) {
      this.turnOff.set({
        title: `Desligar ${service.name}?`,
        text: `É o único serviço ligado em ${category.name}. A categoria também some da Home e dos pedidos novos. ${RUNNING_ORDERS}.`,
        change,
      });
      return;
    }
    await this.change(change);
  }

  async flipCity(city: AdminCity): Promise<void> {
    const change = (): Promise<AdminCatalog> => this.api.setCityActive(city.code, !city.active);
    if (city.active && city.professionals > 0) {
      this.turnOff.set({
        title: `Desligar ${city.name}, ${city.state}?`,
        text: `Novos pedidos dessa cidade vão para a lista de espera. ${RUNNING_ORDERS}, e ${KEPT}`,
        change,
      });
      return;
    }
    if (!city.active && city.waiting > 0) {
      this.opening.set(city);
      return;
    }
    await this.change(change);
  }

  /** A pessoa confirmou: liga a cidade, e o servidor manda o SMS a quem estava esperando. */
  async confirmOpening(): Promise<void> {
    const city = this.opening();
    if (city !== null) {
      await this.change(() => this.api.setCityActive(city.code, true));
      this.opening.set(null);
    }
  }

  /** A pessoa confirmou: desliga e fecha a janela (se falhar, o aviso aparece na tela). */
  async confirmTurnOff(): Promise<void> {
    const asked = this.turnOff();
    if (asked !== null) {
      await this.change(asked.change);
      this.turnOff.set(null);
    }
  }

  /** Muda a categoria aberta de lugar na Home. */
  async moveCategory(category: AdminCategory, step: 1 | -1): Promise<void> {
    const position = this.categories().findIndex(({ code }) => code === category.code) + 1 + step;
    if (position >= 1 && position <= this.categories().length) {
      await this.change(() => this.api.moveCategory(category.code, position));
    }
  }

  // ---- As perguntas -------------------------------------------------------------------------------------------

  askNewQuestion(list: OpenQuestion['list']): void {
    this.openQuestion({ list, index: null, draft: NEW_QUESTION });
  }

  editQuestion(list: OpenQuestion['list'], index: number): void {
    const draft = this.questionsOf(list)[index];
    this.openQuestion({
      list,
      index,
      draft: draft.options.length > 0 ? draft : { ...draft, options: NEW_QUESTION.options },
    });
  }

  questionsOf(list: OpenQuestion['list']): readonly QuestionDraft[] {
    return list === 'common' ? this.commonQuestions() : this.serviceDraft().questions;
  }

  private openQuestion(question: OpenQuestion): void {
    this.questionError.set(null);
    this.question.set(question);
  }

  /** A pergunta escrita na janela, já conferida, entra na lista no lugar dela. */
  async putQuestion(draft: QuestionDraft): Promise<void> {
    const open = this.question();
    if (open !== null) {
      const list = this.questionsOf(open.list);
      const next =
        open.index === null
          ? [...list, draft]
          : list.map((item, index) => (index === open.index ? draft : item));
      await this.replaceQuestions(open.list, next, 'Pergunta salva.');
    }
  }

  async removeQuestion(): Promise<void> {
    const open = this.question();
    if (open !== null) {
      const next = this.questionsOf(open.list).filter((_, index) => index !== open.index);
      await this.replaceQuestions(open.list, next, 'Pergunta removida.');
    }
  }

  /** As de um serviço ficam no rascunho até "Salvar serviço"; as de todos vão para o servidor na hora. */
  private async replaceQuestions(
    list: OpenQuestion['list'],
    questions: readonly QuestionDraft[],
    notice: string,
  ): Promise<void> {
    if (list === 'service') {
      this.serviceDraft.update((draft) => ({ ...draft, questions }));
      this.question.set(null);
      return;
    }
    if (await this.change(() => this.api.saveCommonQuestions(questions), notice)) {
      this.question.set(null);
    } else {
      this.problem.set(null);
      this.questionError.set(TRY_AGAIN);
    }
  }

  // ---- As cidades ---------------------------------------------------------------------------------------------

  searchCity(term: string): Promise<readonly Municipality[]> {
    return this.api.searchMunicipalities(term);
  }

  /** Põe a cidade na lista, desligada. Devolve o que deu errado, para a janela dizer; nulo se deu certo. */
  async addCity(city: Municipality): Promise<string | null> {
    const name = `${city.name}, ${city.state}`;
    try {
      this.store.set(await this.api.addCity(city.ibgeCode));
    } catch (error: unknown) {
      if (toProblem(error).code !== ProblemCodes.cityAlreadyAdded) {
        return TRY_AGAIN;
      }
      await this.store.load();
    }
    this.searchingCity.set(false);
    this.problem.set(null);
    this.notice.set(`${name} está na lista, desligada.`);
    return null;
  }
}
