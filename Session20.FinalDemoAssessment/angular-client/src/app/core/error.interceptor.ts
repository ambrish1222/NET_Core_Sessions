import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth.service';
import { ApiProblem } from './models';

/** What the screens need to know about a failed call. One shape, whatever the status. */
export interface ApiFailure {
  status: number;                       // 0 = the browser never got an answer (network down, or CORS blocked it)
  message: string;                      // safe to show to the user
  fieldErrors: Record<string, string[]>;
  traceId?: string;                     // show it with unexpected errors: support can find the server log entry (Session 16)
}

/**
 * Slide 18: "Handle 401/403 consistently."
 *   401  not logged in or the token expired -> forget the token (the UI shows the login form)
 *   403  logged in but not allowed          -> a clear message; do NOT log out
 *   400  validation                         -> the field errors, for the form
 *   0    no answer: the Network tab shows whether it was CORS (slide 20)
 *   5xx  generic message + the traceId from the server
 * This is a convenience for the user. The API still decides what is allowed (slide 18: "Do not put authorization rules only in Angular").
 */
export const errorInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);

  return next(request).pipe(
    catchError((error: HttpErrorResponse) => {
      const problem = (error.error ?? {}) as ApiProblem;

      if (error.status === 401 && auth.isLoggedIn()) {
        auth.logout();
      }

      const failure: ApiFailure = {
        status: error.status,
        message: messageFor(error.status, problem),
        fieldErrors: problem.errors ?? {},
        traceId: problem.traceId ?? error.headers?.get('X-Trace-Id') ?? undefined
      };
      return throwError(() => failure);
    })
  );
};

function messageFor(status: number, problem: ApiProblem): string {
  switch (status) {
    case 0:
      return 'The server could not be reached. Is the API running, and is this origin allowed by CORS?';
    case 400:
      return problem.title ?? 'Please correct the highlighted fields.';
    case 401:
      return problem.title ?? 'Please log in.';
    case 403:
      return 'You are logged in, but you are not allowed to do that.';
    case 404:
      return 'That item was not found.';
    case 409:
      return 'Someone else changed this item. Reload it and try again.';
    case 429:
      return 'Too many attempts. Please wait a minute.';
    default:
      return 'Something went wrong on the server.';   // never problem.detail for 5xx: it is generic anyway, and the traceId is shown separately
  }
}
