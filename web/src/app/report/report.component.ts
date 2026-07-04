import { Component, DestroyRef, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReceiptService, ReportSummaryResponse, MonthlyReportRow } from '../receipt.service';
import { UserService, User } from '../user.service';
import { AuthService } from '../auth.service';

@Component({
  selector: 'app-report',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './report.component.html',
  styleUrl: './report.component.css'
})
export class ReportComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly receiptService = inject(ReceiptService);
  private readonly userService = inject(UserService);
  private readonly authService = inject(AuthService);

  private readonly monthNames = [
    'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
    'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'
  ];

  readonly monthOptions = this.monthNames.map((label, i) => ({ value: i + 1, label }));
  readonly years: number[] = (() => {
    const cur = new Date().getFullYear();
    return Array.from({ length: 5 }, (_, i) => cur - i);
  })();

  summary: ReportSummaryResponse | null = null;
  loading = false;
  hasError = false;
  drivers: User[] = [];

  selectedYear: number | null = null;
  selectedMonth: number | null = null;
  selectedDriverId: number | null = null;

  get isAdmin(): boolean {
    return this.authService.isAdminOrAbove();
  }

  ngOnInit(): void {
    if (this.isAdmin) {
      this.userService.getDrivers()
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (drivers) => { this.drivers = drivers; },
          error: () => {}
        });
    }
    this.load();
  }

  load(): void {
    this.loading = true;
    this.hasError = false;

    const driverId = this.isAdmin && this.selectedDriverId !== null
      ? this.selectedDriverId
      : undefined;

    this.receiptService.getMonthlySummary(
      this.selectedYear ?? undefined,
      this.selectedMonth ?? undefined,
      driverId
    ).pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (data) => {
          this.summary = data;
          this.loading = false;
        },
        error: (err) => {
          console.error('Erro ao buscar relatório mensal', err);
          this.hasError = true;
          this.loading = false;
        }
      });
  }

  clearFilters(): void {
    this.selectedYear = null;
    this.selectedMonth = null;
    this.selectedDriverId = null;
    this.load();
  }

  async exportExcel(): Promise<void> {
    if (!this.summary?.rows.length) return;

    const { Workbook } = await import('exceljs');
    const workbook = new Workbook();
    const sheet = workbook.addWorksheet('Relatório Mensal');

    sheet.columns = [
      { key: 'period',  width: 18 },
      { key: 'count',   width: 12 },
      { key: 'average', width: 18 },
      { key: 'total',   width: 18 },
    ];

    const headerRow = sheet.addRow(['Mês/Ano', 'Corridas', 'Média (R$)', 'Total (R$)']);
    headerRow.eachCell(cell => {
      cell.font = { bold: true, color: { argb: 'FFFFFFFF' } };
      cell.fill = { type: 'pattern', pattern: 'solid', fgColor: { argb: 'FF5C4300' } };
      cell.alignment = { horizontal: 'center' };
      cell.border = { bottom: { style: 'thin', color: { argb: 'FFCCAA44' } } };
    });

    for (const r of this.summary.rows) {
      const row = sheet.addRow([
        `${this.monthName(r.month)} / ${r.year}`,
        r.count,
        r.averageAmount,
        r.totalAmount,
      ]);
      row.getCell(3).numFmt = '"R$ "#,##0.00';
      row.getCell(4).numFmt = '"R$ "#,##0.00';
      row.getCell(2).alignment = { horizontal: 'center' };
    }

    const totalsRow = sheet.addRow([
      'TOTAL',
      this.summary.totalCount,
      this.summary.averageAmount,
      this.summary.totalAmount,
    ]);
    totalsRow.eachCell(cell => {
      cell.font = { bold: true };
      cell.fill = { type: 'pattern', pattern: 'solid', fgColor: { argb: 'FFFFF8E8' } };
      cell.border = { top: { style: 'medium', color: { argb: 'FFE5D9BC' } } };
    });
    totalsRow.getCell(3).numFmt = '"R$ "#,##0.00';
    totalsRow.getCell(4).numFmt = '"R$ "#,##0.00';
    totalsRow.getCell(2).alignment = { horizontal: 'center' };

    const buffer = await workbook.xlsx.writeBuffer();
    const blob = new Blob([buffer], {
      type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
    });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `relatorio-mensal-${new Date().toISOString().slice(0, 10)}.xlsx`;
    a.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  print(): void {
    window.print();
  }

  monthName(month: number): string {
    return this.monthNames[month - 1] ?? month.toString();
  }

  trackByRow(_index: number, row: MonthlyReportRow): string {
    return `${row.year}-${row.month}`;
  }

  trackByYear(_index: number, y: number): number {
    return y;
  }

  trackByMonthValue(_index: number, m: { value: number }): number {
    return m.value;
  }

  trackByUserId(_index: number, u: User): number {
    return u.id;
  }
}
