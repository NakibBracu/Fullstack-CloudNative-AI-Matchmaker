import { HttpClient, HttpContext, HttpHeaders } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { RegisterCreds, User } from '../../types/user';
import { EMPTY, finalize, Observable, shareReplay, tap } from 'rxjs';
import { environment } from '../../environments/environment';
import { LikesService } from './likes-service';
import { PresenceService } from './presence-service';
import { HubConnectionState } from '@microsoft/signalr/dist/esm/HubConnection';
import { ChangePassword, ChangePasswordResponse } from '../../types/changePassword';
import { ToastService } from './toast-service';
import { Router } from '@angular/router';
import { SKIP_GLOBAL_401 } from '../interceptors/http-context';

@Injectable({
  providedIn: 'root',
})
export class AccountService {
  private http = inject(HttpClient);
  private likesService = inject(LikesService);
  private presenceService = inject(PresenceService);
  currentUser = signal<User | null>(null);
  private baseUrl = environment.apiUrl;
  private toast = inject(ToastService);
  private authChannel = new BroadcastChannel('auth_sync_channel');
  private router = inject(Router);
  private tokenRefreshIntervalId: any = null;
  private tokenRefreshTimeoutId: any = null;

  // 1. The Lock Tracker
  private activeRequests = new Set<string>();

  constructor() {
    this.authChannel.onmessage = (event) => {
      if (event.data === 'logout_triggered') {
        this.clearLocalSessionAndRedirect();
      }
    };
  }

  // 2. Helper to generate just the Headers (since many methods have custom options)
  private getIdempotencyHeaders() {
    return new HttpHeaders({
      'Idempotency-Key': crypto.randomUUID(),
    });
  }

  getCurrentUserFromCookie() {
    return this.http.get<User>(this.baseUrl + 'account/me', { withCredentials: true }).pipe(
      tap((user) => {
        if (user) {
          this.setCurrentUser(user);
          this.startTokenRefreshInterval();
        }
      }),
    );
  }

  // --- METHODS PROTECTED BY IDEMPOTENCY LOCKS ---

  register(creds: RegisterCreds) {
    const lockKey = 'register';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http
      .post<User>(this.baseUrl + 'account/register', creds, {
        withCredentials: true,
        headers: this.getIdempotencyHeaders(),
      })
      .pipe(finalize(() => this.activeRequests.delete(lockKey)));
  }

  login(creds: any) {
    const lockKey = 'login';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http
      .post<any>(this.baseUrl + 'account/login', creds, {
        withCredentials: true,
        context: new HttpContext().set(SKIP_GLOBAL_401, true),
        headers: this.getIdempotencyHeaders(),
      })
      .pipe(
        tap((res) => {
          if (res && !res.requiresMfa) {
            this.setCurrentUser(res);
            this.startTokenRefreshInterval();
          }
        }),
        finalize(() => this.activeRequests.delete(lockKey)),
      );
  }

  confirmEmail(userId: string, token: string) {
    const lockKey = 'confirmEmail';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http
      .post(
        this.baseUrl + 'account/confirm-email',
        { userId, token },
        {
          headers: this.getIdempotencyHeaders(),
        },
      )
      .pipe(finalize(() => this.activeRequests.delete(lockKey)));
  }

  resendConfirmationEmail(email: string) {
    const lockKey = 'resendConfirmEmail';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http
      .post(
        this.baseUrl + 'account/resend-confirmation-email',
        { email },
        {
          headers: this.getIdempotencyHeaders(),
        },
      )
      .pipe(finalize(() => this.activeRequests.delete(lockKey)));
  }

  changePassword(model: ChangePassword) {
    const lockKey = 'changePassword';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http
      .post<ChangePasswordResponse>(this.baseUrl + 'account/change-password', model, {
        headers: this.getIdempotencyHeaders(),
      })
      .pipe(finalize(() => this.activeRequests.delete(lockKey)));
  }

  resetPassword(newPassword: string) {
    const lockKey = 'resetPassword';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    const resetToken = sessionStorage.getItem('resetToken');
    const email = sessionStorage.getItem('resetEmail');

    if (!resetToken || !email) throw new Error('Session expired');

    return this.http
      .post(
        this.baseUrl + 'account/reset-password',
        { email, resetToken, newPassword },
        {
          headers: this.getIdempotencyHeaders(),
        },
      )
      .pipe(finalize(() => this.activeRequests.delete(lockKey)));
  }

  verifyMfa(email: string, challengeId: string, otpCode: string) {
    const lockKey = 'verifyMfa';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http
      .post<any>(
        `${this.baseUrl}account/verify-mfa`,
        { email, challengeId, otpCode },
        {
          headers: this.getIdempotencyHeaders(),
        },
      )
      .pipe(finalize(() => this.activeRequests.delete(lockKey)));
  }

  // --- MISSING ENDPOINTS FROM BACKEND ADDED HERE ---

  requestMfaSetup(phoneNumber: string) {
    const lockKey = 'requestMfaSetup';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http
      .post<{ challengeId: string; message: string }>(
        `${this.baseUrl}account/setup-mfa/request`,
        { phoneNumber },
        {
          headers: this.getIdempotencyHeaders(),
        },
      )
      .pipe(finalize(() => this.activeRequests.delete(lockKey)));
  }

  verifyMfaSetup(challengeId: string, otpCode: string, phoneNumber: string) {
    const lockKey = 'verifyMfaSetup';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http
      .post<User>(
        `${this.baseUrl}account/setup-mfa/verify`,
        { challengeId, otpCode, phoneNumber },
        {
          headers: this.getIdempotencyHeaders(),
        },
      )
      .pipe(
        tap((user) => {
          if (user) this.setCurrentUser(user);
        }),
        finalize(() => this.activeRequests.delete(lockKey)),
      );
  }

  // ------------------------------------------------

  setCurrentUser(user: User) {
    user.roles = this.getRolesFromToken(user);
    this.currentUser.set(user);
    this.likesService.getLikeIds();

    const hubState = this.presenceService.hubConnection?.state;
    if (!this.presenceService.hubConnection || hubState === HubConnectionState.Disconnected) {
      this.presenceService.createHubConnection(user);
    }
  }

  refreshToken() {
    return this.http.post<User>(
      this.baseUrl + 'account/refresh-token',
      {},
      { withCredentials: true },
    );
  }

  // One shared refresh call. If several requests get a 401 at the same moment
  // (e.g. after the laptop wakes up), they all wait for this single refresh instead of each starting one.
  private refreshInFlight$: Observable<User | null> | null = null;

  refreshSession(): Observable<User | null> {
    if (!this.refreshInFlight$) {
      this.refreshInFlight$ = this.refreshToken().pipe(
        tap((user) => {
          if (user) {
            this.setCurrentUser(user);
            this.startTokenRefreshInterval();
          }
        }),
        finalize(() => (this.refreshInFlight$ = null)),
        shareReplay(1),
      );
    }
    return this.refreshInFlight$;
  }

  startTokenRefreshInterval() {
    this.stopTokenRefreshInterval();

    const scheduleNextRefresh = (delayMs: number) => {
      this.tokenRefreshTimeoutId = setTimeout(() => {
        this.http
          .post<User>(this.baseUrl + 'account/refresh-token', {}, { withCredentials: true })
          .subscribe({
            next: (user) => {
              if (user && user.token !== undefined) {
                this.setCurrentUser(user);
                scheduleNextRefresh(5 * 60 * 1000);
              } else {
                this.logout();
              }
            },
            error: (error) => {
              // 401 = the session really ended; the error interceptor already logged the user out.
              if (error?.status === 401) return;
              // Anything else (API restarting during a deploy, Wi-Fi blip, 5xx) is temporary:
              // keep the user logged in and try again in 30 seconds.
              scheduleNextRefresh(30 * 1000);
            },
          });
      }, delayMs);
    };

    scheduleNextRefresh(5 * 60 * 1000);
  }

  logout() {
    this.authChannel.postMessage('logout_triggered');
    this.presenceService.stopHubConnection();

    this.http
      .post(this.baseUrl + 'account/logout', {}, { withCredentials: true })
      .pipe(
        finalize(() => {
          // Now the redirect ONLY happens after the backend finishes
          // and the browser processes the cookie deletion headers.
          this.clearLocalSessionAndRedirect();
        }),
      )
      .subscribe({
        next: () => this.toast.success('Successfully logged out.'),
        error: (err) => console.warn('Logout error:', err),
      });
  }

  private clearLocalSessionAndRedirect() {
    this.stopTokenRefreshInterval();
    localStorage.removeItem('filters');

    if (this.likesService) this.likesService.clearLikeIds();
    if (this.presenceService) this.presenceService.stopHubConnection();

    this.currentUser.set(null);
    if (document.hidden) {
      window.location.href = '/';
    } else {
      this.router.navigateByUrl('/');
    }
  }

  private getRolesFromToken(user: User): string[] {
    if (!user.token) {
      return user.roles || [];
    }

    const payload = user.token.split('.')[1];
    const decodedPayload = atob(payload);
    const jsonPayload = JSON.parse(decodedPayload);

    if (!jsonPayload.role) {
      return [];
    }

    return Array.isArray(jsonPayload.role) ? jsonPayload.role : [jsonPayload.role];
  }

  generateOtp(email: string, recaptchaToken: string) {
    const lockKey = 'generateOtp';

    if (this.activeRequests.has(lockKey)) {
      return EMPTY;
    }

    this.activeRequests.add(lockKey);

    return this.http
      .post<{ challengeId: string; message: string }>(
        this.baseUrl + 'otp/generate',
        { email, recaptchaToken },
        { headers: this.getIdempotencyHeaders() }, // <-- FIX: Wrap in an options object
      )
      .pipe(finalize(() => this.activeRequests.delete(lockKey)));
  }

  verifyOtp(challengeId: string, otp: string) {
    const lockKey = 'verifyOtp';

    if (this.activeRequests.has(lockKey)) {
      return EMPTY;
    }

    this.activeRequests.add(lockKey);

    return this.http
      .post<{ message: string; resetToken: string; email: string }>(
        this.baseUrl + 'otp/verify',
        { challengeId, otp },
        { headers: this.getIdempotencyHeaders() }, // <-- FIX: Call correct method and wrap in object
      )
      .pipe(finalize(() => this.activeRequests.delete(lockKey)));
  }

  saveResetSession(token: string, email: string) {
    sessionStorage.setItem('resetToken', token);
    sessionStorage.setItem('resetEmail', email);
  }

  clearResetSession() {
    sessionStorage.removeItem('resetToken');
    sessionStorage.removeItem('resetEmail');
  }

  hasValidResetSession(): boolean {
    return !!sessionStorage.getItem('resetToken');
  }

  setCurrentUserFromExternalAuth(token?: string) {
    return this.getCurrentUserFromCookie();
  }

  externalRegister(model: any) {
    return this.http.post<User>(this.baseUrl + 'externalauth/external-register', model).pipe(
      tap((user) => {
        if (user) {
          this.setCurrentUser(user);
          this.startTokenRefreshInterval();
        }
      }),
    );
  }

  checkEmail(email: string) {
    return this.http.get<{ isAvailable: boolean }>(
      `${this.baseUrl}account/check-email?email=${email}`,
    );
  }

  stopTokenRefreshInterval() {
    if (this.tokenRefreshTimeoutId) {
      clearTimeout(this.tokenRefreshTimeoutId);
      this.tokenRefreshTimeoutId = null;
    }
  }
}
