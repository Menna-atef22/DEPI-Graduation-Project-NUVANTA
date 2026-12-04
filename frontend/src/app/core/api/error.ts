import { HttpErrorResponse } from '@angular/common/http';

/** Turns the API error contract ({ title, detail, code, errors }) into one readable message. */
export function errorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return 'Cannot reach the server. Check your connection and try again.';
    const body = error.error as { title?: string; detail?: string; errors?: Record<string, string[]> } | string | null;
    if (typeof body === 'string' && body) return body;
    if (body && typeof body === 'object') {
      const fieldErrors = body.errors ? Object.values(body.errors).flat() : [];
      if (fieldErrors.length) return fieldErrors.join(' ');
      if (body.detail && body.detail !== body.title) return body.detail;
      if (body.title) return body.title;
    }
    if (error.status === 403) return 'You do not have permission to do this.';
    if (error.status === 404) return 'Not found.';
  }
  return 'Something went wrong. Please try again.';
}

export function errorCode(error: unknown): string | null {
  if (error instanceof HttpErrorResponse) {
    const body = error.error as { code?: string; errorCode?: string } | null;
    return body?.code ?? body?.errorCode ?? null;
  }
  return null;
}
