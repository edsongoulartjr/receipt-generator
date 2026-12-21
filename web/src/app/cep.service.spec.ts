import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { CepResult, CepService } from './cep.service';

const VIACEP = 'https://viacep.com.br/ws/01001000/json/';
const BRASILAPI = 'https://brasilapi.com.br/api/cep/v1/01001000';

describe('CepService', () => {
  let service: CepService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [HttpClientTestingModule] });
    service = TestBed.inject(CepService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('usa a ViaCEP quando ela responde, sem chamar a BrasilAPI', () => {
    let result: CepResult | undefined;
    service.lookup('01001-000').subscribe(r => (result = r));

    http.expectOne(VIACEP).flush({
      logradouro: 'Praça da Sé', complemento: 'lado ímpar', bairro: 'Sé', localidade: 'São Paulo', uf: 'SP'
    });

    expect(result?.logradouro).toBe('Praça da Sé');
    expect(result?.erro).toBeFalsy();
  });

  it('cai na BrasilAPI quando a ViaCEP dá erro de rede/servidor', () => {
    let result: CepResult | undefined;
    service.lookup('01001000').subscribe(r => (result = r));

    http.expectOne(VIACEP).flush(null, { status: 503, statusText: 'Unavailable' });
    http.expectOne(BRASILAPI).flush({
      cep: '01001000', state: 'SP', city: 'São Paulo', neighborhood: 'Sé', street: 'Praça da Sé'
    });

    expect(result).toEqual({
      logradouro: 'Praça da Sé', complemento: '', bairro: 'Sé', localidade: 'São Paulo', uf: 'SP'
    });
  });

  it('cai na BrasilAPI quando a ViaCEP passa do tempo limite', fakeAsync(() => {
    let result: CepResult | undefined;
    service.lookup('01001000').subscribe(r => (result = r));

    const viaCep = http.expectOne(VIACEP);
    tick(CepService.VIACEP_TIMEOUT_MS + 1);
    expect(viaCep.cancelled).toBeTrue();

    http.expectOne(BRASILAPI).flush({
      cep: '01001000', state: 'SP', city: 'São Paulo', neighborhood: null, street: null
    });

    expect(result?.localidade).toBe('São Paulo');
    expect(result?.logradouro).toBe('');
  }));

  it('tenta a BrasilAPI quando a ViaCEP não encontra o CEP', () => {
    let result: CepResult | undefined;
    service.lookup('01001000').subscribe(r => (result = r));

    http.expectOne(VIACEP).flush({ erro: 'true' });
    http.expectOne(BRASILAPI).flush({
      cep: '01001000', state: 'SP', city: 'São Paulo', neighborhood: 'Sé', street: 'Praça da Sé'
    });

    expect(result?.logradouro).toBe('Praça da Sé');
    expect(result?.erro).toBeFalsy();
  });

  it('retorna erro: true quando nenhuma das duas encontra o CEP', () => {
    let result: CepResult | undefined;
    service.lookup('01001000').subscribe(r => (result = r));

    http.expectOne(VIACEP).flush({ erro: true });
    http.expectOne(BRASILAPI).flush({ message: 'not found' }, { status: 404, statusText: 'Not Found' });

    expect(result?.erro).toBeTrue();
  });

  it('propaga o erro quando as duas falham', () => {
    let failed = false;
    service.lookup('01001000').subscribe({ error: () => (failed = true) });

    http.expectOne(VIACEP).flush(null, { status: 500, statusText: 'Error' });
    http.expectOne(BRASILAPI).flush(null, { status: 500, statusText: 'Error' });

    expect(failed).toBeTrue();
  });
});
