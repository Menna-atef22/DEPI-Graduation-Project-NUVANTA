import { TestBed } from '@angular/core/testing';
import { PageHeader } from './page-header';

describe('PageHeader', () => {
  it('renders the title and the optional subtitle', () => {
    const fixture = TestBed.createComponent(PageHeader);
    fixture.componentRef.setInput('title', 'Budget');
    fixture.componentRef.setInput('subtitle', 'Plan and track');
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Budget');
    expect(text).toContain('Plan and track');
  });

  it('omits the subtitle when none is given', () => {
    const fixture = TestBed.createComponent(PageHeader);
    fixture.componentRef.setInput('title', 'Users');
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelectorAll('p').length).toBe(0);
  });
});
