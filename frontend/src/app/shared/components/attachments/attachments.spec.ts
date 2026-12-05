import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { ApiService } from '../../../core/api/api.service';
import { Attachment } from '../../../core/api/models';
import { AuthService } from '../../../core/auth/auth.service';
import { Attachments } from './attachments';

const doc: Attachment = { attachmentID: 3, entityType: 'PurchaseRequest', entityID: 9, fileName: 'quote.pdf', contentType: 'application/pdf', sizeBytes: 2048, uploadedBy: 5, uploadedByName: 'Mona A', uploadedAt: '2026-12-05T10:00:00Z' };

describe('Attachments', () => {
  const attachments = vi.fn((_t: string, _id: number) => of([doc]));
  const uploadAttachment = vi.fn((_t: string, _id: number, _f: File) => of(doc));
  const deleteAttachment = vi.fn((_id: number) => of(void 0));
  const downloadAttachment = vi.fn((_id: number) => of(new Blob(['x'])));

  function setup(held: string[]) {
    [attachments, uploadAttachment, deleteAttachment, downloadAttachment].forEach((f) => f.mockClear());
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { hasPermission: (...n: string[]) => n.some((x) => held.includes(x)), user: () => ({ id: 5 }) } },
        { provide: ApiService, useValue: { attachments, uploadAttachment, deleteAttachment, downloadAttachment } },
      ],
    });
    const fixture = TestBed.createComponent(Attachments);
    fixture.componentRef.setInput('entityType', 'PurchaseRequest');
    fixture.componentRef.setInput('entityId', 9);
    fixture.detectChanges();
    return { fixture, page: fixture.componentInstance };
  }

  const fileEvent = (file: File) => ({ target: { files: [file], value: 'x' } }) as unknown as Event;

  it('loads the documents of the record it is given', () => {
    const { page } = setup(['Attachment.View']);
    expect(attachments).toHaveBeenCalledWith('PurchaseRequest', 9);
    expect(page.items()).toEqual([doc]);
  });

  it('shows nothing and asks for nothing without the view permission', () => {
    const { fixture } = setup([]);
    expect(attachments).not.toHaveBeenCalled();
    expect(fixture.nativeElement.textContent.trim()).toBe('');
  });

  it('uploads the chosen file and reloads the list', () => {
    const { page } = setup(['Attachment.View', 'Attachment.Add']);
    const file = new File(['%PDF-1.4'], 'new.pdf', { type: 'application/pdf' });
    page.pick(fileEvent(file));
    expect(uploadAttachment).toHaveBeenCalledWith('PurchaseRequest', 9, file);
    expect(attachments).toHaveBeenCalledTimes(2);
    expect(page.busy()).toBe(false);
  });

  it('refuses a file over 5 MB without calling the server', () => {
    const { page } = setup(['Attachment.View', 'Attachment.Add']);
    const big = new File([new Uint8Array(5 * 1024 * 1024 + 1)], 'big.pdf');
    page.pick(fileEvent(big));
    expect(uploadAttachment).not.toHaveBeenCalled();
    expect(page.error()).toContain('5 MB');
  });

  it('shows the server reason when an upload is refused', () => {
    const { page } = setup(['Attachment.View', 'Attachment.Add']);
    uploadAttachment.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 400, error: { title: 'Bad Request', detail: 'The content of the file does not match its extension.' } })) as never);
    page.pick(fileEvent(new File(['MZ'], 'fake.pdf')));
    expect(page.error()).toContain('does not match');
    expect(page.busy()).toBe(false);
  });

  it('removes a document after confirmation and not when the user declines', () => {
    const { page } = setup(['Attachment.View', 'Attachment.Add']);
    vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    page.remove(doc);
    expect(deleteAttachment).not.toHaveBeenCalled();
    page.remove(doc);
    expect(deleteAttachment).toHaveBeenCalledWith(3);
  });

  it('downloads through the API (so the token is sent) and names the file', () => {
    const { page } = setup(['Attachment.View']);
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:x');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    page.download(doc);
    expect(downloadAttachment).toHaveBeenCalledWith(3);
    expect(click).toHaveBeenCalled();
  });

  it('writes sizes in plain units', () => {
    const { page } = setup(['Attachment.View']);
    expect(page.size(300)).toBe('1 KB');
    expect(page.size(2048)).toBe('2 KB');
    expect(page.size(3 * 1024 * 1024)).toBe('3.0 MB');
  });
});
