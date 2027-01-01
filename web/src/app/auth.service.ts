import { Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  AsyncSubject, BehaviorSubject, Observable, catchError, delay, finalize, of, shareReplay, switchMap, tap, throwError
} from 'rxjs';
import { Router } from '@angular/router';
import { API_BASE_URL } from './api.config';

interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresIn: number;
}

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly apiUrl = `${API_BASE_URL}/auth`;
  private readonly accessTokenKey = 'jwt_token';
  private readonly refreshTokenKey = 'refresh_token';

  private isAuthenticatedSubject = new BehaviorSubject<boolean>(this.hasToken());
  private roleSubject = new BehaviorSubject<string | null>(this.getRoleFromToken());

  isAuthenticated$ = this.isAuthenticatedSubject.asObservable();
  role$ = this.roleSubject.asObservable();

  // Renovação em andamento. A API troca o refresh token a cada uso, então só pode haver uma por vez
  private refresh$: Observable<AuthResponse> | null = null;
  private startup$: Observable<unknown> = of(null);

  constructor(private http: HttpClient, private router: Router) { }

  login(credentials: { username: string; password: string }): Observable<AuthResponse> {
    return this.sendLogin(credentials).pipe(
      catchError((error: HttpErrorResponse) => {
        if (error.status !== 0) {
          return throwError(() => error);
        }
        return this.wakeApi().pipe(
          delay(1000),
          switchMap(() => this.sendLogin(credentials))
        );
      })
    );
  }

  // Chamado no boot: renova a sessão em segundo plano, sem segurar a abertura da tela
  startSession(): void {
    const done = new AsyncSubject<unknown>();
    this.startup$ = done;
    this.tryProactiveRefresh().subscribe(done);
  }

  // Emite quando a renovação do boot termina, com ou sem sucesso
  whenReady(): Observable<unknown> {
    return this.startup$;
  }

  // Retorna o novo access token. Chamadas simultâneas compartilham a mesma renovação
  doRefresh(): Observable<AuthResponse> {
    const refreshToken = this.getRefreshToken();
    if (!refreshToken) {
      return throwError(() => new Error('No refresh token available.'));
    }

    this.refresh$ ??= this.http.post<AuthResponse>(`${this.apiUrl}/refresh`, { refreshToken }).pipe(
      tap(response => {
        // O usuário saiu (ou entrou de novo) enquanto a renovação estava em andamento
        if (this.getRefreshToken() !== refreshToken) {
          throw new Error('Session changed during refresh.');
        }
        this.storeTokens(response);
      }),
      catchError((error: unknown) => {
        // Só desloga quando o refresh token é inválido/expirado. Erros de rede (status 0)
        // ou do servidor (5xx) não encerram a sessão — o usuário tenta novamente.
        const rejected = error instanceof HttpErrorResponse && (error.status === 401 || error.status === 403);
        if (rejected && this.getRefreshToken() === refreshToken) {
          this.logout();
        }
        return throwError(() => error);
      }),
      finalize(() => { this.refresh$ = null; }),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    return this.refresh$;
  }

  // Há sessão para continuar sem pedir a senha
  canResumeSession(): boolean {
    return this.hasToken() && (!!this.getRefreshToken() || !this.isAccessTokenExpired());
  }

  // Verifica se o access token está expirado (ou ausente) com margem de 30s
  isAccessTokenExpired(): boolean {
    const payload = this.decodeJwtPayload();
    if (!payload) return true;
    const exp = payload['exp'] as number | undefined;
    if (!exp) return true;
    return (Date.now() / 1000) > (exp - 30);
  }

  // Renova o token se expirado, tolerando cold-start. Nunca emite erro
  private tryProactiveRefresh(): Observable<unknown> {
    if (!this.getRefreshToken() || !this.isAccessTokenExpired()) {
      return of(null);
    }
    return this.doRefresh().pipe(
      catchError((err) => {
        // Backend hibernado (status 0) → acordar e tentar mais uma vez
        if (err instanceof HttpErrorResponse && err.status === 0) {
          return this.wakeApi().pipe(
            delay(1000),
            switchMap(() => this.doRefresh()),
            catchError(() => of(null))
          );
        }
        return of(null);
      })
    );
  }

  logout(): void {
    // Revoga o token no servidor (fire-and-forget)
    this.http.post(`${this.apiUrl}/logout`, {}).subscribe({ error: () => {} });

    this.clearTokens();
    this.isAuthenticatedSubject.next(false);
    this.roleSubject.next(null);
    this.router.navigate(['/login']);
  }

  getToken(): string | null {
    return localStorage.getItem(this.accessTokenKey);
  }

  getRefreshToken(): string | null {
    return localStorage.getItem(this.refreshTokenKey);
  }

  isAuthenticated(): boolean {
    return this.hasToken();
  }

  isSystemAdmin(): boolean {
    return this.getRoleFromToken() === 'SystemAdmin';
  }

  isCoopAdmin(): boolean {
    return this.getRoleFromToken() === 'CoopAdmin';
  }

  isAdminOrAbove(): boolean {
    const role = this.getRoleFromToken();
    return role === 'SystemAdmin' || role === 'CoopAdmin';
  }

  isDriver(): boolean {
    return this.getRoleFromToken() === 'Driver';
  }

  getFullName(): string | null {
    const payload = this.decodeJwtPayload();
    return (payload?.['fullName'] as string) || null;
  }

  getUsername(): string | null {
    const payload = this.decodeJwtPayload();
    return ((payload?.['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name']
      ?? payload?.['name']) as string) || null;
  }

  private sendLogin(credentials: { username: string; password: string }): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/login`, credentials).pipe(
      tap(response => {
        this.storeTokens(response);
        this.isAuthenticatedSubject.next(true);
        this.roleSubject.next(this.getRoleFromToken());
      })
    );
  }

  private storeTokens(response: AuthResponse): void {
    localStorage.setItem(this.accessTokenKey, response.accessToken);
    localStorage.setItem(this.refreshTokenKey, response.refreshToken);
  }

  private clearTokens(): void {
    localStorage.removeItem(this.accessTokenKey);
    localStorage.removeItem(this.refreshTokenKey);
  }

  private hasToken(): boolean {
    return !!this.getToken();
  }

  private wakeApi(): Observable<unknown> {
    const healthUrl = API_BASE_URL.replace(/\/api\/?$/, '/health');
    return this.http.get(healthUrl, { responseType: 'text' }).pipe(
      catchError(() => of(null))
    );
  }

  private getRoleFromToken(): string | null {
    const payload = this.decodeJwtPayload();
    return ((payload?.['role']
      ?? payload?.['http://schemas.microsoft.com/ws/2008/06/identity/claims/role']) as string) || null;
  }

  private decodeJwtPayload(): Record<string, unknown> | null {
    const token = this.getToken();
    if (!token) return null;
    try {
      const b64 = this.toBase64Url(token.split('.')[1]);
      const bytes = Uint8Array.from(atob(b64), c => c.charCodeAt(0));
      return JSON.parse(new TextDecoder().decode(bytes));
    } catch {
      return null;
    }
  }

  private toBase64Url(value: string): string {
    const normalized = value.replace(/-/g, '+').replace(/_/g, '/');
    const padding = normalized.length % 4;
    return padding ? normalized + '='.repeat(4 - padding) : normalized;
  }
}
