import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { DEFAULT_CURRENCY_CODE, LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { appConfig } from './app.config';
import { localeProviders } from './locale';

// Intl usa espaço não separável entre "R$" e o número
const normalize = (s: string | null) => (s ?? '').replace(/\u00a0/g, ' ');

describe('localeProviders (pt-BR)', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...localeProviders, CurrencyPipe, DecimalPipe, DatePipe]
    });
  });

  it('define pt-BR e BRL como padrão', () => {
    expect(TestBed.inject(LOCALE_ID)).toBe('pt-BR');
    expect(TestBed.inject(DEFAULT_CURRENCY_CODE)).toBe('BRL');
  });

  it('formata moeda no padrão brasileiro', () => {
    const currency = TestBed.inject(CurrencyPipe);

    expect(normalize(currency.transform(678.54, 'BRL', 'symbol', '1.2-2'))).toBe('R$ 678,54');
    expect(normalize(currency.transform(4958.04, 'BRL', 'symbol', '1.2-2'))).toBe('R$ 4.958,04');
    expect(normalize(currency.transform(1234567.5, 'BRL', 'symbol', '1.2-2'))).toBe('R$ 1.234.567,50');
  });

  it('formata números com vírgula decimal', () => {
    expect(TestBed.inject(DecimalPipe).transform(1234.5, '1.2-2')).toBe('1.234,50');
  });

  it('mantém o formato de data dd/MM/yyyy', () => {
    expect(TestBed.inject(DatePipe).transform(new Date(2026, 11, 20, 23, 18), 'dd/MM/yyyy')).toBe('20/12/2026');
  });

  it('está registrado na configuração da aplicação', () => {
    const provided = (appConfig.providers as unknown[]).filter(p => localeProviders.includes(p as never));
    expect(provided.length).toBe(localeProviders.length);
  });
});
