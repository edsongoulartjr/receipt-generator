import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Observable, Subject, of, throwError } from 'rxjs';
import { ReceiptsComponent } from './receipts.component';
import { AuthService } from '../auth.service';
import { Client, ClientService } from '../client.service';
import { Receipt, ReceiptService } from '../receipt.service';
import { ShareService } from '../share.service';
import { User, UserService } from '../user.service';

describe('ReceiptsComponent — reenvio do recibo', () => {
  let component: ReceiptsComponent;
  let addReceipt: jasmine.Spy<(receipt: Receipt) => Observable<Receipt>>;
  let addClient: jasmine.Spy<(client: Client) => Observable<Client>>;

  const lostResponse = () => throwError(() => new Error('sem conexão'));
  const issued = (receipt: Receipt) => of({ ...receipt, id: 1, number: 1 });
  const sent = (call: number): Receipt => addReceipt.calls.argsFor(call)[0];

  beforeEach(() => {
    addReceipt = jasmine.createSpy('addReceipt').and.callFake(issued);
    addClient = jasmine.createSpy('addClient').and.callFake((client: Client) => of({ ...client, id: 7 }));
    const page = { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 1 };

    TestBed.configureTestingModule({
      imports: [ReceiptsComponent],
      providers: [
        { provide: ReceiptService, useValue: { generateReceiptPdf: () => of(new Blob()), addReceipt, getReceipts: () => of(page), deleteReceipt: () => of(undefined) } },
        { provide: ClientService, useValue: { addClient, getClients: () => of([]) } },
        { provide: AuthService, useValue: { isAdminOrAbove: () => false } },
        { provide: UserService, useValue: { getProfile: () => of({}) } },
        { provide: ShareService, useValue: {} }
      ]
    });
    component = TestBed.createComponent(ReceiptsComponent).componentInstance;
    component.currentReceipt.amount = 88;
  });

  it('usa o mesmo identificador ao tentar de novo depois de uma falha', async () => {
    addReceipt.and.callFake(lostResponse);
    await component.saveReceipt();
    await component.saveReceipt();

    expect(sent(0).requestId).toMatch(/^[0-9a-f-]{36}$/);
    expect(sent(1).requestId).toBe(sent(0).requestId);
  });

  it('usa outro identificador para o próximo recibo, mesmo que seja igual', async () => {
    await component.saveReceipt();
    component.currentReceipt.amount = 88;
    await component.saveReceipt();

    expect(sent(1).requestId).toBeTruthy();
    expect(sent(1).requestId).not.toBe(sent(0).requestId);
  });

  it('usa outro identificador quando o recibo é corrigido depois da falha', async () => {
    addReceipt.and.callFake(lostResponse);
    await component.saveReceipt();
    component.currentReceipt.amount = 98;
    await component.saveReceipt();

    expect(sent(1).requestId).toBeTruthy();
    expect(sent(1).requestId).not.toBe(sent(0).requestId);
  });

  it('usa outro identificador depois que um recibo é cancelado', async () => {
    addReceipt.and.callFake(lostResponse);
    await component.saveReceipt();
    component.deleteReceipt({ id: 1, description: 'Corrida', amount: 88 });
    component.confirmDelete();
    await component.saveReceipt();

    expect(sent(1).requestId).toBeTruthy();
    expect(sent(1).requestId).not.toBe(sent(0).requestId);
  });

  it('não cadastra o cliente novo outra vez ao tentar de novo', async () => {
    addReceipt.and.callFake(lostResponse);
    component.onClientNameChange('Cliente Novo');
    await component.saveReceipt();
    await component.saveReceipt();

    expect(addClient).toHaveBeenCalledTimes(1);
    expect(sent(1).clientId).toBe(7);
    expect(sent(1).requestId).toBeTruthy();
    expect(sent(1).requestId).toBe(sent(0).requestId);
  });
});

describe('ReceiptsComponent — edição do recibo', () => {
  let component: ReceiptsComponent;
  let updateReceipt: jasmine.Spy<(id: number, receipt: Receipt) => Observable<void>>;
  let addClient: jasmine.Spy<(client: Client) => Observable<Client>>;
  let profile: Subject<Partial<User>>;

  // Como a API devolve: com o cliente aninhado e sem clientId
  const saved: Receipt = {
    id: 5, number: 3, description: 'Corrida', amount: 88,
    client: { id: 7, name: 'Empresa ABC', address: 'Rua A, 10', taxId: '' },
    issuerName: 'Nome antigo', issuerPhone: '(11) 90000-0001', issuerEmail: 'antigo@example.com'
  };
  const sent = (): Receipt => updateReceipt.calls.mostRecent().args[1];

  beforeEach(() => {
    updateReceipt = jasmine.createSpy('updateReceipt').and.returnValue(of(undefined));
    addClient = jasmine.createSpy('addClient').and.callFake((client: Client) => of({ ...client, id: 99 }));
    profile = new Subject();
    const page = { items: [saved], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 };

    TestBed.configureTestingModule({
      imports: [ReceiptsComponent],
      providers: [
        { provide: ReceiptService, useValue: { updateReceipt, getReceipts: () => of(page), deleteReceipt: () => of(undefined) } },
        { provide: ClientService, useValue: { addClient, getClients: () => of([saved.client]) } },
        { provide: AuthService, useValue: { isAdminOrAbove: () => false, getUsername: () => 'motorista' } },
        { provide: UserService, useValue: { getProfile: () => profile } },
        { provide: ShareService, useValue: {} }
      ]
    });
    component = TestBed.createComponent(ReceiptsComponent).componentInstance;
    component.ngOnInit();
  });

  it('mantém o cliente do recibo, sem cadastrar outro', async () => {
    component.editReceipt(saved);
    component.currentReceipt.amount = 98;
    await component.saveReceipt();

    expect(addClient).not.toHaveBeenCalled();
    expect(sent().clientId).toBe(7);
    expect(sent().amount).toBe(98);
  });

  it('permite tirar o cliente do recibo', async () => {
    component.editReceipt(saved);
    component.onClientNameChange('');
    await component.saveReceipt();

    expect(addClient).not.toHaveBeenCalled();
    expect(sent().clientId).toBeUndefined();
  });

  it('permite trocar por um cliente novo', async () => {
    component.editReceipt(saved);
    component.onClientNameChange('Cliente Novo');
    await component.saveReceipt();

    expect(addClient).toHaveBeenCalledTimes(1);
    expect(sent().clientId).toBe(99);
  });

  it('mantém o emissor que já estava no recibo', async () => {
    component.editReceipt(saved);
    await component.saveReceipt();

    expect(sent().issuerName).toBe('Nome antigo');
    expect(sent().issuerPhone).toBe('(11) 90000-0001');
    expect(sent().issuerEmail).toBe('antigo@example.com');
  });

  it('não põe o contato do perfil num recibo que não tinha', async () => {
    component.editReceipt({ ...saved, issuerPhone: undefined, issuerEmail: undefined });
    profile.next({ phone: '(11) 95555-5555', email: 'perfil@example.com' });
    await component.saveReceipt();

    expect(sent().issuerPhone).toBeUndefined();
    expect(sent().issuerEmail).toBeUndefined();
  });

  it('fecha a edição quando o próprio recibo é cancelado', () => {
    component.editReceipt(saved);
    component.deleteReceipt(saved);
    component.confirmDelete();

    expect(component.editingReceipt).toBeFalse();
    expect(component.currentReceipt.id).toBeUndefined();
  });

  it('mantém a edição quando outro recibo é cancelado', () => {
    component.editReceipt(saved);
    component.deleteReceipt({ ...saved, id: 6 });
    component.confirmDelete();

    expect(component.editingReceipt).toBeTrue();
    expect(component.currentReceipt.id).toBe(5);
  });

  it('leva até o formulário ao tocar em Editar', () => {
    const scroll = spyOn(window, 'scrollTo');
    component.editReceipt(saved);

    expect(scroll).toHaveBeenCalled();
  });
});

describe('ReceiptsComponent — mensagens ao emitir', () => {
  let fixture: ComponentFixture<ReceiptsComponent>;
  let component: ReceiptsComponent;
  let addReceipt: jasmine.Spy<(receipt: Receipt) => Observable<Receipt>>;
  let updateReceipt: jasmine.Spy<(id: number, receipt: Receipt) => Observable<void>>;
  let addClient: jasmine.Spy<(client: Client) => Observable<Client>>;

  const fail = (status: number, error?: unknown) => throwError(() => new HttpErrorResponse({ status, error }));
  const text = (selector: string): string =>
    Array.from((fixture.nativeElement as HTMLElement).querySelectorAll(selector), e => e.textContent?.trim()).join('|');

  async function submit(): Promise<string> {
    await component.saveReceipt();
    fixture.detectChanges();
    return text('.form-message.error');
  }

  beforeEach(() => {
    addReceipt = jasmine.createSpy('addReceipt').and.callFake((r: Receipt) => of({ ...r, id: 1, number: 1 }));
    updateReceipt = jasmine.createSpy('updateReceipt').and.returnValue(of(undefined));
    addClient = jasmine.createSpy('addClient').and.callFake((client: Client) => of({ ...client, id: 7 }));
    const page = { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 };

    TestBed.configureTestingModule({
      imports: [ReceiptsComponent],
      providers: [
        { provide: ReceiptService, useValue: { generateReceiptPdf: () => of(new Blob()), addReceipt, updateReceipt, getReceipts: () => of(page) } },
        { provide: ClientService, useValue: { addClient, getClients: () => of([]) } },
        {
          provide: AuthService,
          useValue: { isAdminOrAbove: () => false, isDriver: () => true, getUsername: () => 'motorista', getFullName: () => 'Motorista' }
        },
        { provide: UserService, useValue: { getProfile: () => of({}) } },
        { provide: ShareService, useValue: {} }
      ]
    });
    fixture = TestBed.createComponent(ReceiptsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    component.onClientNameChange('Cliente Novo');
    component.currentReceipt.amount = 50;
  });

  it('pede o valor e leva ao campo, sem cadastrar cliente', async () => {
    component.currentReceipt.amount = 0;

    expect(await submit()).toBe('Informe o valor do recibo.');
    expect(document.activeElement?.id).toBe('amount');
    expect(addClient).not.toHaveBeenCalled();
    expect(addReceipt).not.toHaveBeenCalled();
  });

  it('pede a descrição, sem cadastrar cliente', async () => {
    component.currentReceipt.description = '   ';

    expect(await submit()).toBe('Informe a descrição do serviço.');
    expect(document.activeElement?.id).toBe('description');
    expect(addClient).not.toHaveBeenCalled();
    expect(addReceipt).not.toHaveBeenCalled();
  });

  it('avisa quando a data de fim é anterior à de início, mesmo com as datas ocultas', async () => {
    component.currentReceipt.serviceStartDate = '2026-06-02';
    component.currentReceipt.serviceEndDate = '2026-06-01';

    expect(await submit()).toBe('A data de fim não pode ser anterior à data de início.');
    expect(addClient).not.toHaveBeenCalled();
    expect(addReceipt).not.toHaveBeenCalled();
  });

  it('apaga o aviso do campo quando o motorista corrige', async () => {
    component.currentReceipt.amount = 0;
    await submit();

    const amount = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#amount')!;
    amount.value = '5000';
    amount.dispatchEvent(new Event('input', { bubbles: true }));
    fixture.detectChanges();

    expect(text('.form-message.error')).toBe('');
  });

  it('emite a corrida que passa da meia-noite e avisa que termina no dia seguinte', async () => {
    component.showExtras = true;
    component.currentReceipt.startTime = '23:50';
    component.currentReceipt.endTime = '00:20';
    fixture.detectChanges();

    expect(text('.field-hint')).toContain('Termina no dia seguinte');
    expect(await submit()).toBe('');
    expect(addReceipt.calls.mostRecent().args[0].startTime).toContain('T23:50');
    expect(addReceipt.calls.mostRecent().args[0].endTime).toContain('T00:20');
  });

  it('não fala em dia seguinte quando a corrida termina no mesmo dia', () => {
    component.showExtras = true;
    component.currentReceipt.startTime = '10:00';
    component.currentReceipt.endTime = '10:00';
    fixture.detectChanges();

    expect(text('.field-hint')).not.toContain('dia seguinte');
  });

  it('sem resposta, fala da conexão e diz que pode tentar de novo', async () => {
    addReceipt.and.returnValue(fail(0));

    const message = await submit();
    expect(message).toContain('Sem conexão');
    expect(message).toContain('não será duplicado');
  });

  it('com dado recusado, mostra o motivo da API e não culpa a conexão', async () => {
    addReceipt.and.returnValue(fail(400, 'Motorista ou cliente não encontrado, ou inativo.'));
    expect(await submit()).toBe('Motorista ou cliente não encontrado, ou inativo.');

    addReceipt.and.returnValue(fail(400, { errors: { Amount: ['The field Amount must be between'] } }));
    expect(await submit()).toBe('Algum dado não foi aceito. Confira o formulário e tente de novo.');
  });

  it('com falha do servidor, não culpa a conexão', async () => {
    addReceipt.and.returnValue(fail(500));

    const message = await submit();
    expect(message).toContain('servidor');
    expect(message.toLowerCase()).not.toContain('conexão');
  });

  it('ao cadastrar o cliente sem conexão, fala da conexão', async () => {
    addClient.and.returnValue(fail(0));

    expect(await submit()).toContain('Sem conexão');
    expect(addReceipt).not.toHaveBeenCalled();
  });

  it('ao editar recibo que foi cancelado em outro lugar, explica', async () => {
    updateReceipt.and.returnValue(fail(404));
    component.editReceipt({ id: 5, description: 'Corrida', amount: 88 });

    expect(await submit()).toContain('pode ter sido cancelado');
  });
});

describe('ReceiptsComponent — compartilhar o PDF', () => {
  let fixture: ComponentFixture<ReceiptsComponent>;
  let component: ReceiptsComponent;
  let generateReceiptPdf: jasmine.Spy<(id: number) => Observable<Blob>>;
  let sharePdf: jasmine.Spy<ShareService['sharePdf']>;
  let downloadPdf: jasmine.Spy<ShareService['downloadPdf']>;

  const issued: Receipt = { id: 1, number: 1, description: 'Corrida', amount: 50 };
  const pdf = new Blob(['pdf'], { type: 'application/pdf' });
  const banner = (): HTMLElement | null =>
    (fixture.nativeElement as HTMLElement).querySelector('.receipt-created-banner');
  const expiredTap = () => Promise.reject(new DOMException('toque expirado', 'NotAllowedError'));

  async function settle(): Promise<void> {
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }

  async function issue(): Promise<void> {
    component.currentReceipt.amount = 50;
    await component.saveReceipt();
    await settle();
  }

  async function tap(element: HTMLElement | null): Promise<void> {
    Array.from(element!.querySelectorAll('button')).find(b => /compartilhar|enviar/i.test(b.textContent!))!.click();
    await settle();
  }

  const card = (): HTMLElement => (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('.receipt-card')!;

  beforeEach(() => {
    generateReceiptPdf = jasmine.createSpy('generateReceiptPdf').and.returnValue(of(pdf));
    sharePdf = jasmine.createSpy('sharePdf').and.resolveTo(true);
    downloadPdf = jasmine.createSpy('downloadPdf');
    spyOn(console, 'error');
    const page = { items: [issued], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 };

    TestBed.configureTestingModule({
      imports: [ReceiptsComponent],
      providers: [
        {
          provide: ReceiptService,
          useValue: {
            generateReceiptPdf, addReceipt: () => of(issued), updateReceipt: () => of(undefined),
            deleteReceipt: () => of(undefined), getReceipts: () => of(page)
          }
        },
        { provide: ClientService, useValue: { getClients: () => of([]) } },
        {
          provide: AuthService,
          useValue: { isAdminOrAbove: () => false, isDriver: () => true, getUsername: () => 'motorista', getFullName: () => 'Motorista' }
        },
        { provide: UserService, useValue: { getProfile: () => of({}) } },
        { provide: ShareService, useValue: { sharePdf, downloadPdf } }
      ]
    });
    fixture = TestBed.createComponent(ReceiptsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('baixa o PDF ao emitir e usa o arquivo pronto no toque', async () => {
    await issue();
    expect(generateReceiptPdf).toHaveBeenCalledOnceWith(1);
    expect(sharePdf).not.toHaveBeenCalled();

    await tap(banner());
    expect(sharePdf.calls.mostRecent().args[0]).toBe(pdf);
    expect(generateReceiptPdf).toHaveBeenCalledTimes(1);
  });

  it('se o toque vem antes de o PDF chegar, espera o mesmo download', async () => {
    const download = new Subject<Blob>();
    generateReceiptPdf.and.returnValue(download);
    await issue();
    await tap(banner());

    expect(banner()!.textContent).toContain('Preparando');
    expect(sharePdf).not.toHaveBeenCalled();

    download.next(pdf);
    await settle();
    expect(sharePdf).toHaveBeenCalledTimes(1);
    expect(generateReceiptPdf).toHaveBeenCalledTimes(1);
  });

  it('não incomoda se o download antecipado falhar, e o toque tenta de novo', async () => {
    generateReceiptPdf.and.returnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await issue();
    expect(component.shareFeedback).toBe('');

    generateReceiptPdf.and.returnValue(of(pdf));
    await tap(banner());
    expect(generateReceiptPdf).toHaveBeenCalledTimes(2);
    expect(sharePdf).toHaveBeenCalledTimes(1);
  });

  it('fecha o aviso de sucesso só depois de compartilhar', async () => {
    let finish!: (shared: boolean) => void;
    sharePdf.and.returnValue(new Promise(resolve => { finish = resolve; }));
    await issue();
    await tap(banner());
    expect(banner()).not.toBeNull();

    finish(true);
    await settle();
    expect(banner()).toBeNull();
  });

  it('mantém o aviso quando o motorista desiste de compartilhar', async () => {
    sharePdf.and.callFake(() => Promise.reject(new DOMException('cancelado', 'AbortError')));
    await issue();
    await tap(banner());

    expect(banner()).not.toBeNull();
    expect(component.shareFeedback).toBe('');
  });

  it('se o toque expirou, guarda o PDF e pede um novo toque', async () => {
    sharePdf.and.callFake(expiredTap);
    await tap(card());

    expect(card().textContent).toContain('Enviar PDF');
    expect(component.shareFeedback).toContain('PDF pronto');

    sharePdf.and.resolveTo(true);
    await tap(card());
    expect(sharePdf).toHaveBeenCalledTimes(2);
    expect(generateReceiptPdf).toHaveBeenCalledTimes(1);
    expect(card().textContent).not.toContain('Enviar PDF');
  });

  it('se o navegador recusa também o novo toque, baixa o arquivo', async () => {
    sharePdf.and.callFake(expiredTap);
    await tap(card());
    expect(downloadPdf).not.toHaveBeenCalled();

    await tap(card());
    expect(downloadPdf).toHaveBeenCalledOnceWith(pdf, 'Coopertaxi-Jundiai-recibo-000001.pdf');
    expect(component.shareFeedback).toContain('baixado');
    expect(card().textContent).not.toContain('Enviar PDF');
  });

  it('sem conexão, explica que o recibo já foi emitido', async () => {
    generateReceiptPdf.and.returnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await tap(card());

    expect(component.shareFeedback).toContain('Sem conexão');
    expect(component.shareFeedback).toContain('já foi emitido');
  });

  it('mostra o aviso na tela mesmo com a lista rolada', async () => {
    generateReceiptPdf.and.returnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await tap(card());

    const feedback = (fixture.nativeElement as HTMLElement).querySelector('.share-feedback')!;
    expect(getComputedStyle(feedback).position).toBe('fixed');
  });

  it('o aviso novo não some no tempo do aviso anterior', async () => {
    generateReceiptPdf.and.returnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    jasmine.clock().install();
    try {
      await component.shareReceipt(issued);
      jasmine.clock().tick(11000);
      await component.shareReceipt(issued);
      jasmine.clock().tick(2000);
      expect(component.shareFeedback).toContain('Sem conexão');
      jasmine.clock().tick(10000);
      expect(component.shareFeedback).toBe('');
    } finally {
      jasmine.clock().uninstall();
    }
  });

  it('baixa outro PDF depois de editar o recibo', async () => {
    await issue();
    component.editReceipt(issued);
    await component.saveReceipt();
    await settle();

    expect(banner()).toBeNull();
    await tap(card());
    expect(generateReceiptPdf).toHaveBeenCalledTimes(2);
  });

  it('fecha o aviso quando o recibo emitido é cancelado', async () => {
    await issue();
    component.deleteReceipt(issued);
    component.confirmDelete();
    await settle();

    expect(banner()).toBeNull();
  });
});

describe('ReceiptsComponent — lista legível', () => {
  // O id é interno; o número é o que sai no PDF e se repete entre motoristas
  const receipt: Receipt = { id: 20, number: 5, description: 'Corrida', amount: 50, driverName: 'Maria' };

  function render(isAdmin: boolean): HTMLElement {
    const page = { items: [receipt], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 };
    TestBed.configureTestingModule({
      imports: [ReceiptsComponent],
      providers: [
        { provide: ReceiptService, useValue: { getReceipts: () => of(page) } },
        { provide: ClientService, useValue: { getClients: () => of([]) } },
        {
          provide: AuthService,
          useValue: { isAdminOrAbove: () => isAdmin, isDriver: () => !isAdmin, getUsername: () => 'u', getFullName: () => 'U' }
        },
        { provide: UserService, useValue: { getProfile: () => of({}), getUsers: () => of([]), getDrivers: () => of([]) } },
        { provide: ShareService, useValue: {} }
      ]
    });
    const fixture = TestBed.createComponent(ReceiptsComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  const rgb = (color: string): number[] => color.match(/[\d.]+/g)!.map(Number);

  function luminance(color: string): number {
    const [r, g, b] = rgb(color).map(v => v / 255).map(v => v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
  }

  function contrast(a: string, b: string): number {
    const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x);
    return (light + 0.05) / (dark + 0.05);
  }

  it('mostra o número do recibo, e não o id, no cartão e na tabela', () => {
    const root = render(false);

    expect(root.querySelector('.receipt-card strong')!.textContent).toBe('#000005');
    expect(root.querySelector('tbody td')!.textContent).toBe('000005');
    expect(root.querySelector('thead th')!.textContent).toBe('Nº');
  });

  it('identifica o motorista no cartão só para administradores', () => {
    expect(render(true).querySelector('.receipt-card')!.textContent).toContain('Motorista: Maria');
    TestBed.resetTestingModule();
    expect(render(false).querySelector('.receipt-card')!.textContent).not.toContain('Maria');
  });

  it('usa contraste de pelo menos 4,5:1 no Compartilhar e nos textos de apoio', () => {
    const root = render(false);
    const share = root.querySelector<HTMLButtonElement>('.btn-share')!;

    expect(contrast(getComputedStyle(share).color, getComputedStyle(share).backgroundColor)).toBeGreaterThanOrEqual(4.5);
    share.disabled = true; // "Preparando..." aparece com o botão desabilitado
    expect(getComputedStyle(share).opacity).toBe('1'); // transparência reduziria o contraste medido abaixo
    expect(contrast(getComputedStyle(share).color, getComputedStyle(share).backgroundColor)).toBeGreaterThanOrEqual(4.5);

    const formBackground = 'rgb(255, 253, 246)';
    expect(contrast(getComputedStyle(root.querySelector('.optional-hint')!).color, formBackground)).toBeGreaterThanOrEqual(4.5);
  });
});
