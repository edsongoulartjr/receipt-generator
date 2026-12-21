import { registerLocaleData } from '@angular/common';
import localePt from '@angular/common/locales/pt';
import { DEFAULT_CURRENCY_CODE, LOCALE_ID, Provider } from '@angular/core';

// Sem isso o Angular usa en-US: "R$678.54" em vez de "R$ 678,54" nos pipes currency/number.
registerLocaleData(localePt, 'pt-BR');

export const localeProviders: Provider[] = [
  { provide: LOCALE_ID, useValue: 'pt-BR' },
  { provide: DEFAULT_CURRENCY_CODE, useValue: 'BRL' }
];
