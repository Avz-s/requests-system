import { HttpEvent, HttpRequest } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Observable, of } from 'rxjs';
import { USER_NAME_HEADER, userNameInterceptor } from './user-name.interceptor';
import { UserNameService } from './user-name.service';

describe('userNameInterceptor', () => {
  /** Runs the interceptor and returns the request it passed on. */
  function intercept(request: HttpRequest<unknown>): HttpRequest<unknown> {
    let passed!: HttpRequest<unknown>;
    const next = (forwarded: HttpRequest<unknown>): Observable<HttpEvent<unknown>> => {
      passed = forwarded;
      return of();
    };
    TestBed.runInInjectionContext(() => userNameInterceptor(request, next)).subscribe();
    return passed;
  }

  beforeEach(() => TestBed.inject(UserNameService).name.set('נועה לוי'));

  it('sends the name percent-encoded as UTF-8 on changes (Q25), and not on reads', () => {
    const patch = intercept(new HttpRequest('PATCH', '/api/requests/7/status', {}));
    const read = intercept(new HttpRequest('GET', '/api/requests'));

    expect(patch.headers.get(USER_NAME_HEADER)).toBe(encodeURIComponent('נועה לוי'));
    expect(decodeURIComponent(patch.headers.get(USER_NAME_HEADER)!)).toBe('נועה לוי');
    expect(read.headers.has(USER_NAME_HEADER)).toBe(false);
  });

  it('sends nothing when no name was set (the API answers 400)', () => {
    TestBed.inject(UserNameService).name.set(null);

    expect(intercept(new HttpRequest('POST', '/api/requests/bulk-status', {})).headers.has(USER_NAME_HEADER)).toBe(false);
  });
});
