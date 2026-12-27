import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  AdminCatalog,
  CategoryInput,
  Municipality,
  QuestionDraft,
  ServiceInput,
} from './admin-catalog.models';

const ROUTE = '/api/admin/catalog';

/**
 * As rotas de "Serviços e cidades" do painel. Só falam HTTP. Toda mudança devolve o catálogo inteiro como ficou: a tela
 * mostra o que o servidor guardou, nunca o que ela acha que mudou.
 */
@Injectable({ providedIn: 'root' })
export class AdminCatalogApi {
  private readonly http = inject(HttpClient);

  get(): Promise<AdminCatalog> {
    return firstValueFrom(this.http.get<AdminCatalog>(ROUTE));
  }

  createCategory(input: CategoryInput): Promise<AdminCatalog> {
    return firstValueFrom(this.http.post<AdminCatalog>(`${ROUTE}/categories`, input));
  }

  updateCategory(code: string, input: CategoryInput): Promise<AdminCatalog> {
    return this.put(`categories/${code}`, input);
  }

  /** O lugar na Home, a partir de 1. */
  moveCategory(code: string, position: number): Promise<AdminCatalog> {
    return this.put(`categories/${code}/position`, { position });
  }

  setCategoryActive(code: string, active: boolean): Promise<AdminCatalog> {
    return this.put(`categories/${code}/active`, { active });
  }

  createService(category: string, input: ServiceInput): Promise<AdminCatalog> {
    return firstValueFrom(
      this.http.post<AdminCatalog>(`${ROUTE}/categories/${category}/services`, input),
    );
  }

  updateService(code: string, input: ServiceInput): Promise<AdminCatalog> {
    return this.put(`services/${code}`, input);
  }

  setServiceActive(code: string, active: boolean): Promise<AdminCatalog> {
    return this.put(`services/${code}/active`, { active });
  }

  saveCommonQuestions(questions: readonly QuestionDraft[]): Promise<AdminCatalog> {
    return this.put('questions', { questions });
  }

  searchMunicipalities(search: string): Promise<readonly Municipality[]> {
    return firstValueFrom(
      this.http.get<readonly Municipality[]>(`${ROUTE}/municipalities`, { params: { search } }),
    );
  }

  addCity(ibgeCode: number): Promise<AdminCatalog> {
    return firstValueFrom(this.http.post<AdminCatalog>(`${ROUTE}/cities`, { ibgeCode }));
  }

  setCityActive(code: string, active: boolean): Promise<AdminCatalog> {
    return this.put(`cities/${code}/active`, { active });
  }

  private put(path: string, body: unknown): Promise<AdminCatalog> {
    return firstValueFrom(this.http.put<AdminCatalog>(`${ROUTE}/${path}`, body));
  }
}
