import { HttpHeaders, HttpResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { ReportInfo, ReportResult } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Reports } from './reports';

const aging: ReportInfo = { id: 'payables-aging', title: 'Payables aging', description: '', parameters: [{ key: 'asOf', label: 'As of', type: 'date' }, { key: 'financialPeriodId', label: 'Period', type: 'period' }] };
const result: ReportResult = { id: 'payables-aging', title: 'Payables aging', generatedAtUtc: '', parameters: '', columns: [{ key: 'supplier', label: 'Supplier', type: 'text' }], rows: [], totals: {}, note: null };

describe('Reports', () => {
  const runReport = vi.fn((_id: string, _q: Record<string, unknown>) => of(result));
  const exportReport = vi.fn((_id: string, _q: Record<string, unknown>) => of(new HttpResponse<Blob>({ body: new Blob(['x']), headers: new HttpHeaders({ 'Content-Disposition': 'attachment; filename="r.csv"' }) })));

  function setup(held: string[]) {
    runReport.mockClear(); exportReport.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { hasPermission: (...n: string[]) => n.some((x) => held.includes(x)) } },
        { provide: ApiService, useValue: { reportCatalogue: () => of([aging]), periods: () => of([]), runReport, exportReport } },
      ],
    });
    return TestBed.createComponent(Reports).componentInstance;
  }

  it('sends only the filled-in parameters of the chosen report', () => {
    const page = setup(['Report.View']);
    page.choose(aging);
    page.values = { asOf: '2026-06-30', financialPeriodId: null, stray: 'ignored' };
    page.run();

    expect(runReport).toHaveBeenCalledWith('payables-aging', { asOf: '2026-06-30' });
    expect(page.result()).toEqual(result);
  });

  it('choosing another report clears the previous result and values', () => {
    const page = setup(['Report.View']);
    page.choose(aging); page.values = { asOf: '2026-01-01' }; page.run();
    page.choose(aging);
    expect(page.result()).toBeNull();
    expect(page.values).toEqual({});
  });

  it('the export button depends on Report.Export', () => {
    expect(setup(['Report.View']).canExport()).toBe(false);
  });

  it('exports with the same parameters as the screen', () => {
    const page = setup(['Report.View', 'Report.Export']);
    expect(page.canExport()).toBe(true);
    page.choose(aging); page.values = { asOf: '2026-06-30' };
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:x');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    page.exportCsv();

    expect(exportReport).toHaveBeenCalledWith('payables-aging', { asOf: '2026-06-30' });
  });
});
