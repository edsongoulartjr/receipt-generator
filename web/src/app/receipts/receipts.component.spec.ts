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
        { provide: ReceiptService, useValue: { addReceipt, getReceipts: () => of(page), deleteReceipt: () => of(undefined) } },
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
        { provide: ReceiptService, useValue: { addReceipt, updateReceipt, getReceipts: () => of(page) } },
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
