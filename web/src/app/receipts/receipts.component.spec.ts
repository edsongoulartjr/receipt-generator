import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { ReceiptsComponent } from './receipts.component';
import { AuthService } from '../auth.service';
import { Client, ClientService } from '../client.service';
import { Receipt, ReceiptService } from '../receipt.service';
import { ShareService } from '../share.service';
import { UserService } from '../user.service';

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
