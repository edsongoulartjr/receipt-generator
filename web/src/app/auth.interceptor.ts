import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);

  // Não recebem Bearer nem esperam a renovação: são as chamadas que a própria renovação usa
  if (isPublicEndpoint(req)) {
    return next(req);
  }

  return authService.whenReady().pipe(
    switchMap(() => {
      const token = authService.getToken();

      return next(token ? withBearer(req, token) : req).pipe(
        catchError((error: HttpErrorResponse) => {
          if (error.status !== 401) {
            return throwError(() => error);
          }
          return retryAfter401(req, next, authService, token);
        })
      );
    })
  );
};

function retryAfter401(
  req: HttpRequest<unknown>,
  next: Parameters<HttpInterceptorFn>[1],
  authService: AuthService,
  sentToken: string | null
) {
  // Outra requisição já renovou enquanto esta estava em andamento
  const currentToken = authService.getToken();
  if (currentToken && currentToken !== sentToken) {
    return next(withBearer(req, currentToken));
  }

  // Sem refresh token não há como continuar a sessão
  if (!authService.getRefreshToken() && authService.isAuthenticated()) {
    authService.logout();
  }

  return authService.doRefresh().pipe(
    switchMap(response => next(withBearer(req, response.accessToken)))
  );
}

function isPublicEndpoint(req: HttpRequest<unknown>): boolean {
  return req.url.includes('/auth/login')
    || req.url.includes('/auth/refresh')
    || req.url.includes('/auth/logout')
    || req.url.endsWith('/health');
}

function withBearer(req: HttpRequest<unknown>, token: string): HttpRequest<unknown> {
  return req.clone({ headers: req.headers.set('Authorization', `Bearer ${token}`) });
}
