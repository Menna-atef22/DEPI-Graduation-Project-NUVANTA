import { TestBed } from '@angular/core/testing';
import { StatusBadge } from './status-badge';

describe('StatusBadge', () => {
  function render(status: string): HTMLElement {
    const fixture = TestBed.createComponent(StatusBadge);
    fixture.componentRef.setInput('status', status);
    fixture.detectChanges();
    return fixture.nativeElement.querySelector('span') as HTMLElement;
  }

  it('shows the status text', () => {
    expect(render('Approved').textContent?.trim()).toBe('Approved');
  });

  it('uses a green badge for good outcomes and a red one for failures', () => {
    expect(render('Completed').className).toContain('bg-green-100');
    expect(render('Failed').className).toContain('bg-red-100');
    expect(render('Mismatch').className).toContain('bg-red-100');
  });

  it('falls back to gray for an unknown status', () => {
    expect(render('Something else').className).toContain('bg-gray-100');
  });
});
