import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { UserNameService } from './user-name.service';

export const USER_NAME_HEADER = 'X-User-Name';

/**
 * Adds X-User-Name to API calls that change data. The name is percent-encoded as UTF-8 (Q25),
 * because a header cannot carry Hebrew characters; the API decodes it.
 */
export const userNameInterceptor: HttpInterceptorFn = (request, next) => {
  const name = inject(UserNameService).name();
  if (!name || request.method === 'GET' || !request.url.startsWith('/api/')) {
    return next(request);
  }

  return next(request.clone({ setHeaders: { [USER_NAME_HEADER]: encodeURIComponent(name) } }));
};
