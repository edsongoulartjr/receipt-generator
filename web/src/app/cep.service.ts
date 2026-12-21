import { Injectable } from '@angular/core';
import { HttpBackend, HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Observable, catchError, map, of, switchMap, throwError, timeout } from 'rxjs';

export interface CepResult {
  logradouro: string;
  complemento: string;
  bairro: string;
  localidade: string;
  uf: string;
  erro?: boolean;
}

interface BrasilApiCep {
  cep: string;
  state: string;
  city: string;
  neighborhood: string | null;
  street: string | null;
}

const NOT_FOUND: CepResult = {
  logradouro: '', complemento: '', bairro: '', localidade: '', uf: '', erro: true
};

@Injectable({ providedIn: 'root' })
export class CepService {
  /** Tempo máximo de espera da ViaCEP antes de tentar a BrasilAPI. */
  static readonly VIACEP_TIMEOUT_MS = 4000;

  private readonly http: HttpClient;

  constructor(handler: HttpBackend) {
    // HttpBackend bypasses all interceptors — the JWT must not leave our domain
    this.http = new HttpClient(handler);
  }

  /**
   * Consulta a ViaCEP; se ela falhar, demorar demais ou não encontrar o CEP,
   * tenta a BrasilAPI. Só retorna erro se as duas falharem.
   * CEP inexistente nas duas resulta em `{ erro: true }`.
   */
  lookup(cep: string): Observable<CepResult> {
    const digits = cep.replace(/\D/g, '');

    return this.fromViaCep(digits).pipe(
      switchMap(result => (result.erro ? this.fromBrasilApi(digits) : of(result))),
      catchError(() => this.fromBrasilApi(digits))
    );
  }

  private fromViaCep(digits: string): Observable<CepResult> {
    return this.http
      .get<Omit<CepResult, 'erro'> & { erro?: boolean | string }>(`https://viacep.com.br/ws/${digits}/json/`)
      .pipe(
        timeout(CepService.VIACEP_TIMEOUT_MS),
        // A ViaCEP já respondeu tanto `erro: true` quanto `erro: "true"`
        map(r => (r.erro === true || r.erro === 'true' ? NOT_FOUND : { ...r, erro: undefined }))
      );
  }

  private fromBrasilApi(digits: string): Observable<CepResult> {
    return this.http.get<BrasilApiCep>(`https://brasilapi.com.br/api/cep/v1/${digits}`).pipe(
      map(r => ({
        logradouro: r.street ?? '',
        complemento: '',
        bairro: r.neighborhood ?? '',
        localidade: r.city ?? '',
        uf: r.state ?? ''
      })),
      catchError((err: unknown) =>
        err instanceof HttpErrorResponse && err.status === 404 ? of(NOT_FOUND) : throwError(() => err)
      )
    );
  }
}
