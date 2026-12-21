import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { ClientsComponent } from './clients.component';
import { ClientService } from '../client.service';
import { CepResult, CepService } from '../cep.service';

const RIBEIRAO: CepResult = {
  logradouro: 'Rua Professora Maura Maria Porto Vianna', complemento: '',
  bairro: 'Jardim Santa Cecília', localidade: 'Ribeirão Preto', uf: 'SP'
};
const SE: CepResult = {
  logradouro: 'Praça da Sé', complemento: 'lado ímpar',
  bairro: 'Sé', localidade: 'São Paulo', uf: 'SP'
};
const NOT_FOUND: CepResult = {
  logradouro: '', complemento: '', bairro: '', localidade: '', uf: '', erro: true
};

describe('ClientsComponent — preenchimento por CEP', () => {
  let component: ClientsComponent;
  let lookup: jasmine.Spy<(cep: string) => Observable<CepResult>>;
  let responses: Record<string, Observable<CepResult>>;

  /** Simula o usuário digitando o CEP caractere a caractere. */
  function type(cep: string): void {
    for (let i = 1; i <= cep.length; i++) component.onZipCodeChange(cep.slice(0, i));
  }

  /** Simula o usuário apagando o campo inteiro com backspace. */
  function erase(): void {
    for (let v = component.zipCode; v.length > 0; v = v.slice(0, -1)) component.onZipCodeChange(v.slice(0, -1));
  }

  beforeEach(() => {
    responses = {
      '14026574': of(RIBEIRAO),
      '01001000': of(SE),
      '99999999': of(NOT_FOUND)
    };
    lookup = jasmine.createSpy('lookup').and.callFake((cep: string) => responses[cep] ?? throwError(() => new Error('rede')));

    TestBed.configureTestingModule({
      imports: [ClientsComponent],
      providers: [
        { provide: CepService, useValue: { lookup } },
        { provide: ClientService, useValue: { getClients: () => of([]) } }
      ]
    });
    component = TestBed.createComponent(ClientsComponent).componentInstance;
  });

  it('preenche o endereço ao digitar o CEP completo', () => {
    type('14026574');

    expect(lookup).toHaveBeenCalledOnceWith('14026574');
    expect(component.street).toBe(RIBEIRAO.logradouro);
    expect(component.zipCode).toBe('14026-574');
  });

  it('ao apagar e digitar outro CEP, substitui o endereço preenchido automaticamente', () => {
    type('14026574');
    erase();
    type('01001000');

    expect(lookup).toHaveBeenCalledTimes(2);
    expect(component.street).toBe('Praça da Sé');
    expect(component.neighborhood).toBe('Sé');
    expect(component.city).toBe('São Paulo');
    expect(component.state).toBe('SP');
  });

  it('ao apagar e digitar o mesmo CEP de novo, busca outra vez', () => {
    type('14026574');
    component.street = '';
    erase();
    type('14026574');

    expect(lookup).toHaveBeenCalledTimes(2);
    expect(component.street).toBe(RIBEIRAO.logradouro);
  });

  it('mantém o que o usuário editou à mão ao trocar o CEP', () => {
    type('14026574');
    component.street = 'Rua digitada pelo usuário';
    erase();
    type('01001000');

    expect(component.street).toBe('Rua digitada pelo usuário');
    expect(component.city).toBe('São Paulo');
  });

  it('nunca mexe em número e complemento', () => {
    component.number = '42';
    component.complement = 'Sala 3';
    type('01001000');

    expect(component.number).toBe('42');
    expect(component.complement).toBe('Sala 3');
  });

  it('limpa o endereço automático anterior quando o novo CEP não existe', () => {
    type('14026574');
    erase();
    type('99999999');

    expect(component.cepStatus).toBe('not-found');
    expect(component.street).toBe('');
    expect(component.city).toBe('');
  });

  it('na edição, trocar o CEP substitui o endereço salvo do cliente', () => {
    component.editClient({
      id: 1, name: 'Cliente', address: '', taxId: '', zipCode: '14026-574',
      street: RIBEIRAO.logradouro, neighborhood: RIBEIRAO.bairro, city: RIBEIRAO.localidade, state: 'SP'
    });
    erase();
    type('01001000');

    expect(component.street).toBe('Praça da Sé');
    expect(component.city).toBe('São Paulo');
  });

  it('mostra erro quando a consulta falha', () => {
    type('12345678');

    expect(component.cepStatus).toBe('error');
  });
});
