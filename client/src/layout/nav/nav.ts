import { Component, inject, OnDestroy, OnInit, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AccountService } from '../../core/services/account-service';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { ToastService } from '../../core/services/toast-service';
import { themes } from '../themes';
import { BusyService } from '../../core/services/busy-service';
import { UnreadMessagesService } from '../../core/services/unread-messages-service';
import { HasRole } from '../../shared/directives/has-role';
import { HttpErrorResponse } from '@angular/common/http';
import { LoginErrorResponse } from '../../types/login-error-response';
import { environment } from '../../environments/environment';
import { Subscription, timer } from 'rxjs';
@Component({
  selector: 'app-nav',
  imports: [FormsModule, RouterLink, RouterLinkActive, HasRole],
  templateUrl: './nav.html',
  styleUrl: './nav.css',
})
export class Nav implements OnInit, OnDestroy {
  protected showPassword = false;
  // Add this output to tell the parent (app.html) to open the sidebar
  toggleSidebar = output<void>();
  protected creds: any = {};
  protected accountService = inject(AccountService);
  private router = inject(Router);
  private toast = inject(ToastService);
  protected selectedTheme = signal<string>(localStorage.getItem('theme') || 'light');
  protected themes = themes;
  protected loading = signal(false);
  protected busyService = inject(BusyService);
  protected unreadMessages = inject(UnreadMessagesService);
  showMfaPrompt = false;
  // Lockout tracking variables
  lockoutTimeRemaining = signal(0);
  private lockoutSub?: Subscription;
  protected readonly env = environment;

  ngOnInit(): void {
    document.documentElement.setAttribute('data-theme', this.selectedTheme());
  }

  // Cleanup to prevent memory leaks if user navigates away
  ngOnDestroy(): void {
    this.lockoutSub?.unsubscribe();
  }

  handleSelectTheme(theme: string) {
    this.selectedTheme.set(theme);
    localStorage.setItem('theme', theme);
    document.documentElement.setAttribute('data-theme', theme);
    const elem = document.activeElement as HTMLDivElement;
    if (elem) {
      elem.blur();
    }
  }

  handleSelectUserItem() {
    const elem = document.activeElement as HTMLDivElement;
    if (elem) {
      elem.blur();
    }
  }

  login() {
    // 1. CHECK LOCAL STORAGE BEFORE HITTING THE BACKEND
    const lockoutKey = `lockout_${this.creds.email.toLowerCase()}`;
    const lockedUntil = localStorage.getItem(lockoutKey);

    if (lockedUntil) {
      const remainingSeconds = Math.ceil((parseInt(lockedUntil) - Date.now()) / 1000);
      if (remainingSeconds > 0) {
        // User refreshed, but is still locked out. Resume the exact timer and abort request.
        this.startLockoutTimer(remainingSeconds);
        this.toast.error('Account is still locked.');
        return;
      } else {
        // Lockout expired, clear the old storage
        localStorage.removeItem(lockoutKey);
      }
    }

    // Prevent manual submission if locked
    if (this.lockoutTimeRemaining() > 0) return;

    this.loading.set(true);

    return this.accountService.login(this.creds).subscribe({
      // next: (result: any) => {
      //   console.log(result);

      //   this.router.navigateByUrl('/members');
      //   this.toast.success('Login successful');
      // },
      next: (res: any) => {
        // console.log(res);
        if (res.requiresMfa) {
          // ADD THIS LINE: Show the message returned from your backend (e.g., "OTP sent to your registered mobile number.")
          this.toast.success(res.message || 'OTP requested. Please check your phone.');
          this.router.navigate(['/verify-mfa'], {
            state: {
              challengeId: res.challengeId,
              email: res.email, // Needed for VerifyMfaDto
            },
          });
        } else {
          // --- NORMAL LOGIN ---
          // Check the DTO property we just added
          if (!res.twoFactorEnabled) {
            this.showMfaPrompt = true; // Show the DaisyUI popup
          }
          this.router.navigateByUrl('/members');
          this.toast.success('Login successful');
        }
      },
      error: (error: HttpErrorResponse) => {
        console.log(error);

        // CHECK FOR 423 LOCKED STATUS
        // 2. CATCH THE 423 AND CALCULATE TRUE REMAINING TIME
        if (error.status === 423) {
          // Parse the exact UTC expiration time sent by the backend
          const lockoutEnd = new Date(error.error.lockoutEnd).getTime();

          // Save it to localStorage so it survives page refreshes
          localStorage.setItem(lockoutKey, lockoutEnd.toString());

          // Calculate exactly how many seconds are left
          const remainingSeconds = Math.max(0, Math.ceil((lockoutEnd - Date.now()) / 1000));

          this.startLockoutTimer(remainingSeconds);
          this.toast.error(error.error?.message || 'Account locked.');
          this.loading.set(false);
          return;
        }

        const errorResponse = error.error as LoginErrorResponse;

        if (error.status === 401 && errorResponse.code === 'EMAIL_NOT_CONFIRMED') {
          this.loading.set(false);

          this.router.navigate(['/account/confirm-email'], {
            queryParams: {
              email: this.creds.email,
            },
          });

          return;
        }

        this.toast.error(errorResponse?.message ?? 'Login failed');
        this.loading.set(false);
      },

      complete: () => {
        this.loading.set(false);
      },
    });
  }

  logout() {
    this.accountService.logout();
    this.router.navigateByUrl('/');
  }

  loginWithGoogle() {
    // Matches the api/externalauth route in your controller
    window.location.href = `${environment.apiUrl}externalauth/external-login?provider=Google`;
  }

  skipMfa() {
    this.showMfaPrompt = false;
    this.proceedToDashboard();
  }

  setupMfa() {
    this.showMfaPrompt = false;
    // Route to your MFA setup page (e.g., scan QR code, add phone number)
    this.router.navigate(['/setup-mfa']);
  }

  private proceedToDashboard() {
    this.router.navigate(['/members']);
  }

  // Timer Logic
  private startLockoutTimer(seconds: number) {
    this.lockoutTimeRemaining.set(seconds);

    // Clear any existing timer just in case
    this.lockoutSub?.unsubscribe();

    // RxJS timer that ticks every 1000ms (1 second)
    this.lockoutSub = timer(0, 1000).subscribe(() => {
      const current = this.lockoutTimeRemaining();
      if (current > 0) {
        this.lockoutTimeRemaining.set(current - 1);
      } else {
        // Stop timer when it hits 0
        this.lockoutSub?.unsubscribe();
      }
    });
  }

  // Formats remaining seconds into "M:SS" string for the template
  formatLockoutTime(): string {
    const totalSeconds = this.lockoutTimeRemaining();
    const minutes = Math.floor(totalSeconds / 60);
    const seconds = totalSeconds % 60;
    return `${minutes}:${seconds.toString().padStart(2, '0')}`;
  }
}
