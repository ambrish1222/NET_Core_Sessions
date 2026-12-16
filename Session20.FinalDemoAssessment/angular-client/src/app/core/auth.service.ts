import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { tap } from 'rxjs';
import { environment } from '../../environments/environment';
import { LoginRequest, LoginResponse } from './models';

/**
 * Logs in and remembers the token.
 *
 * The token is kept IN MEMORY only (a signal): it disappears on a page refresh, and no script on the page can read it from
 * localStorage. That is the safer default (slide 11: tokens are secrets). The price is "log in again after F5"; a real app
 * would use a short-lived token plus a refresh mechanism, which is outside this course.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly tokenSignal = signal<string | null>(null);
  private readonly userSignal = signal<LoginResponse['user'] | null>(null);

  readonly token = this.tokenSignal.asReadonly();
  readonly user = this.userSignal.asReadonly();
  readonly isLoggedIn = computed(() => this.tokenSignal() !== null);

  login(request: LoginRequest) {
    return this.http
      .post<LoginResponse>(`${environment.apiUrl}/api/auth/login`, request)
      .pipe(
        tap(response => {
          this.tokenSignal.set(response.accessToken);
          this.userSignal.set(response.user);
        })
      );
  }

  logout(): void {
    this.tokenSignal.set(null);
    this.userSignal.set(null);
  }
}
