import { TestBed } from '@angular/core/testing';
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
