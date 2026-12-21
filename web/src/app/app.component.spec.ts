import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { AppComponent } from './app.component';
import { AuthService } from './auth.service';

describe('AppComponent', () => {
  let isAuthenticated$: BehaviorSubject<boolean>;

  beforeEach(async () => {
    isAuthenticated$ = new BehaviorSubject(false);

    const authStub: Partial<AuthService> = {
      isAuthenticated$: isAuthenticated$.asObservable(),
      getFullName: () => 'Maria Souza',
      getUsername: () => 'maria',
      isSystemAdmin: () => false,
      isCoopAdmin: () => false,
      isAdminOrAbove: () => false,
      logout: () => undefined
    };

    await TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: authStub }]
    }).compileComponents();
  });

  it('cria o componente', () => {
    const fixture = TestBed.createComponent(AppComponent);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('renderiza a navegação e o router-outlet dentro do app-shell', () => {
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('app-navigation')).not.toBeNull();
    expect(el.querySelector('main.app-shell router-outlet')).not.toBeNull();
  });

  it('esconde a barra de navegação quando não autenticado', () => {
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('header.navbar')).toBeNull();
  });

  it('mostra a barra de navegação com o nome do usuário quando autenticado', () => {
    isAuthenticated$.next(true);
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('header.navbar')).not.toBeNull();
    expect(el.querySelector('.user-name')?.textContent).toContain('Maria Souza');
  });
});
