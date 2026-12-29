import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Job, JobSummary } from './job.models';

const ROUTE = '/api/marketplace/professional/jobs';

/** Os serviços para que o profissional foi contratado. */
@Injectable({ providedIn: 'root' })
export class JobsApi {
  private readonly http = inject(HttpClient);

  list(): Promise<readonly JobSummary[]> {
    return firstValueFrom(this.http.get<readonly JobSummary[]>(ROUTE));
  }

  get(id: string): Promise<Job> {
    return firstValueFrom(this.http.get<Job>(`${ROUTE}/${id}`));
  }

  photo(id: string, position: number): Promise<Blob> {
    return firstValueFrom(
      this.http.get(`${ROUTE}/${id}/photos/${position}`, { responseType: 'blob' }),
    );
  }

  /** Desiste do serviço: o cliente recebe tudo de volta, e o pedido volta a receber propostas. */
  async leave(id: string): Promise<void> {
    await firstValueFrom(this.http.post(`${ROUTE}/${id}/cancellation`, null));
  }
}
