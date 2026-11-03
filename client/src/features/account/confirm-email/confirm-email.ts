import { Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { AccountService } from '../../../core/services/account-service';
import { Subscription } from 'rxjs/internal/Subscription';
import { interval } from 'rxjs/internal/observable/interval';

@Component({
  selector: 'app-confirm-email',
  imports: [],
  templateUrl: './confirm-email.html',
  styleUrl: './confirm-email.css',
})
export class ConfirmEmail implements OnInit, OnDestroy {
  private route = inject(ActivatedRoute);
  private accountService = inject(AccountService);
  private router = inject(Router);

  protected loading = signal(true);
  protected success = signal(false);
  protected errorMessage = signal<string | null>(null);

  // Resend confirmation email state
  protected resendLoading = signal(false);
  protected resendCooldown = signal(0);
  protected resendMessage = signal('');

  // Email used for the resend confirmation request
  private email = '';

  // Used to clean up the countdown timer
  private timerSubscription?: Subscription;

  ngOnInit(): void {
    const userId = this.route.snapshot.queryParamMap.get('userId');
    const token = this.route.snapshot.queryParamMap.get('token');

    // Email passed from login page
    const email = this.route.snapshot.queryParamMap.get('email');

    if (email) {
      this.email = email;
    }

    // 1. User arrived through the email confirmation link
    if (userId && token) {
      this.confirmEmail(userId, token);
      return;
    }

    // 2. User is already logged in but email is not confirmed
    const currentUser = this.accountService.currentUser();

    if (currentUser) {
      this.email = currentUser.email;

      this.loading.set(false);
      this.errorMessage.set(
        'Your email address has not been confirmed yet. Please check your email or resend the confirmation link.',
      );

      return;
    }

    // 3. User came from login with an unconfirmed email
    if (this.email) {
      this.loading.set(false);
      this.errorMessage.set(
        'Your email address has not been confirmed yet. Please check your email or resend the confirmation link.',
      );

      return;
    }

    // 4. No confirmation link and no email available
    this.loading.set(false);
    this.errorMessage.set('Invalid confirmation link.');
  }

  private confirmEmail(userId: string, token: string): void {
    this.accountService.confirmEmail(userId, token).subscribe({
      next: () => {
        this.loading.set(false);
        this.success.set(true);
      },
      error: (error) => {
        console.error('Email confirmation failed:', error);

        this.loading.set(false);

        if (error.error?.errors) {
          this.errorMessage.set('This confirmation link is invalid or has expired.');
        } else {
          this.errorMessage.set(error.error?.message ?? 'Unable to confirm your email address.');
        }
      },
    });
  }

  protected resendConfirmationEmail(): void {
    if (!this.email || this.resendCooldown() > 0) {
      return;
    }

    this.resendLoading.set(true);
    this.resendMessage.set('');

    this.accountService.resendConfirmationEmail(this.email).subscribe({
      next: () => {
        this.resendLoading.set(false);

        this.resendMessage.set(
          'If your account exists and is not confirmed, a new confirmation email has been sent.',
        );

        this.startResendCooldown();
      },
      error: (error) => {
        console.error('Failed to resend confirmation email:', error);

        this.resendLoading.set(false);

        if (error.status === 429) {
          this.resendMessage.set(
            error.error?.message ?? 'Please wait before requesting another confirmation email.',
          );

          return;
        }

        this.resendMessage.set('Unable to process the confirmation email request.');
      },
    });
  }

  private startResendCooldown(): void {
    // 5 minutes = 300 seconds
    this.resendCooldown.set(300);

    // Make sure an old timer is not still running
    this.timerSubscription?.unsubscribe();

    this.timerSubscription = interval(1000).subscribe(() => {
      const remaining = this.resendCooldown() - 1;

      if (remaining <= 0) {
        this.resendCooldown.set(0);
        this.timerSubscription?.unsubscribe();
        return;
      }

      this.resendCooldown.set(remaining);
    });
  }

  protected get resendCooldownText(): string {
    const seconds = this.resendCooldown();

    const minutes = Math.floor(seconds / 60);
    const remainingSeconds = seconds % 60;

    return `${minutes}:${remainingSeconds.toString().padStart(2, '0')}`;
  }

  protected goToLogin(): void {
    this.router.navigateByUrl('/');
  }

  ngOnDestroy(): void {
    this.timerSubscription?.unsubscribe();
  }
}
