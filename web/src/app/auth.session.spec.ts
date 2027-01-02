import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { API_BASE_URL } from './api.config';
import { appConfig } from './app.config';
import { guestGuard } from './auth.guard';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

const REFRESH = `${API_BASE_URL}/auth/refresh`;
const DATA = `${API_BASE_URL}/receipts`;
const HEALTH = API_BASE_URL.replace(/\/api\/?$/, '/health');

function jwt(name: string, expiresInSeconds: number): string {
  const payload = { name, role: 'Driver', exp: Math.floor(Date.now() / 1000) + expiresInSeconds };
  return `h.${btoa(JSON.stringify(payload))}.s`;
}

describe('Sessão na abertura do portal', () => {
  const expired = jwt('antigo', -3600);
  const renewed = jwt('novo', 3600);
  const tokens = { accessToken: renewed, refreshToken: 'r2', expiresIn: 3600 };

  let auth: AuthService;
  let http: HttpClient;
  let api: HttpTestingController;
  let navigate: jasmine.Spy;

  function setup(access: string | null, refresh: string | null): void {
    localStorage.clear();
    if (access) localStorage.setItem('jwt_token', access);
    if (refresh) localStorage.setItem('refresh_token', refresh);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting()
      ]
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpClient);
    api = TestBed.inject(HttpTestingController);
    navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
  }

  afterEach(() => {
    api.verify();
    localStorage.clear();
  });

  function get(): { body?: unknown; status?: number; failed?: boolean } {
    const result: { body?: unknown; status?: number; failed?: boolean } = {};
    http.get(DATA).subscribe({
      next: body => { result.body = body; },
      error: error => { result.failed = true; result.status = error.status; }
    });
    return result;
  }

  it('a inicialização do app não devolve nada para o Angular esperar', () => {
    setup(expired, 'r1');
    const initializer = (appConfig.providers as { useFactory?: (a: AuthService) => () => unknown }[])
      .find(provider => provider.useFactory)!.useFactory!(auth);

    expect(initializer()).toBeUndefined();
    api.expectOne(REFRESH).flush(tokens);
  });

  it('segura as requisições até a renovação terminar e usa o token novo', () => {
    setup(expired, 'r1');
    auth.startSession();
    const a = get();
    const b = get();

    api.expectNone(DATA);
    api.expectOne(REFRESH).flush(tokens);

    const requests = api.match(DATA);
    expect(requests.length).toBe(2);
    requests.forEach(r => {
      expect(r.request.headers.get('Authorization')).toBe(`Bearer ${renewed}`);
      r.flush('ok');
    });
    expect([a.body, b.body]).toEqual(['ok', 'ok']);
  });

  it('com token válido não renova nem atrasa', () => {
    setup(renewed, 'r1');
    auth.startSession();
    const a = get();

    api.expectNone(REFRESH);
    api.expectOne(DATA).flush('ok');
    expect(a.body).toBe('ok');
  });

  it('API fora do ar: acorda, tenta de novo e libera a tela sem deslogar', fakeAsync(() => {
    setup(expired, 'r1');
    auth.startSession();
    const a = get();

    api.expectOne(REFRESH).error(new ProgressEvent('error'));
    api.expectOne(HEALTH).error(new ProgressEvent('error'));
    tick(1000);
    api.expectOne(REFRESH).error(new ProgressEvent('error'));
    api.expectOne(DATA).error(new ProgressEvent('error'));

    expect(a.failed).toBeTrue();
    expect(auth.getRefreshToken()).toBe('r1');
    expect(navigate).not.toHaveBeenCalled();
  }));

  it('sessão vencida na API: vai para o login uma única vez', () => {
    setup(expired, 'r1');
    auth.startSession();
    const a = get();

    api.expectOne(REFRESH).flush(null, { status: 401, statusText: 'Unauthorized' });
    api.expectOne(`${API_BASE_URL}/auth/logout`).flush(null);
    api.expectOne(DATA).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(a.failed).toBeTrue();
    expect(auth.isAuthenticated()).toBeFalse();
    expect(navigate).toHaveBeenCalledOnceWith(['/login']);
  });

  it('vários 401 ao mesmo tempo geram uma só renovação', () => {
    setup(renewed, 'r1');
    const a = get();
    const b = get();
    api.match(DATA).forEach(r => r.flush(null, { status: 401, statusText: 'Unauthorized' }));

    api.expectOne(REFRESH).flush({ ...tokens, accessToken: 'outro' });
    api.match(DATA).forEach(r => r.flush('ok'));
    expect([a.body, b.body]).toEqual(['ok', 'ok']);
  });

  it('se a renovação falhar, nenhuma requisição fica presa', () => {
    setup(renewed, 'r1');
    const a = get();
    const b = get();
    api.match(DATA).forEach(r => r.flush(null, { status: 401, statusText: 'Unauthorized' }));
    api.expectOne(REFRESH).flush(null, { status: 503, statusText: 'Unavailable' });

    expect([a.status, b.status]).toEqual([503, 503]);
    expect(auth.isAuthenticated()).toBeTrue();
  });

  it('sair durante a renovação não loga a pessoa de volta', () => {
    setup(expired, 'r1');
    auth.startSession();
    auth.logout();
    api.expectOne(`${API_BASE_URL}/auth/logout`).flush(null);
    api.expectOne(REFRESH).flush(tokens);

    expect(auth.getToken()).toBeNull();
    expect(auth.getRefreshToken()).toBeNull();
  });

  const opens = () => TestBed.runInInjectionContext(() => String(guestGuard({} as never, {} as never)));

  it('o login leva quem já tem sessão para os recibos', () => {
    setup(expired, 'r1');
    expect(opens()).toBe('/receipts');
  });

  it('o login abre para quem não tem como continuar a sessão', () => {
    setup(expired, null);
    expect(opens()).toBe('true');
  });

  it('o login abre para quem não entrou', () => {
    setup(null, null);
    expect(opens()).toBe('true');
  });
});
