import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { environment } from '../../environments/environment';
import { AuthService } from './auth.service';

/**
 * Slide 18: "An HTTP interceptor can attach the access token WHEN APPROPRIATE."
 * Appropriate = the request goes to OUR API. The token must never be sent to another site (a CDN, a third-party API),
 * so the URL is checked first. The login request itself carries no token yet.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const token = inject(AuthService).token();
  const isOurApi = request.url.startsWith(environment.apiUrl);

  if (token && isOurApi) {
    request = request.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
  }
  return next(request);
};
