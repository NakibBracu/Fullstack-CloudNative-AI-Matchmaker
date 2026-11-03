import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AccountService } from '../../../core/services/account-service';
import { Router, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { ToastService } from '../../../core/services/toast-service';

@Component({
  selector: 'app-verify-mfa',
  imports: [CommonModule, ReactiveFormsModule, RouterLink],
  templateUrl: './verify-mfa.html',
  styleUrl: './verify-mfa.css',
})
export class VerifyMfa {
  private fb = inject(FormBuilder);
  private accountService = inject(AccountService);
  private router = inject(Router);
  private toastService = inject(ToastService);
  private cdr = inject(ChangeDetectorRef);

  private challengeId = history.state.challengeId;
  private email = history.state.email;

  form = this.fb.nonNullable.group({
    otpCode: ['', [Validators.required, Validators.minLength(6), Validators.maxLength(6)]],
  });

  isLoading = false;
  error = '';

  constructor() {
    if (!this.challengeId || !this.email) {
      this.router.navigate(['/']);
    }
  }

  onSubmit(): void {
    if (this.form.invalid || this.isLoading) return;

    this.isLoading = true;
    this.error = '';

    const otpCode = this.form.getRawValue().otpCode;

    this.accountService.verifyMfa(this.email, this.challengeId, otpCode).subscribe({
      next: (userDto) => {
        // We do not reset isLoading or call detectChanges here because the component is destroyed during navigation
        this.accountService.setCurrentUser(userDto);
        this.toastService.success('MFA verified successfully! Welcome back.');
        this.router.navigate(['/members']);
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading = false;

        // Grab the exact message from the backend (handling casing variations)
        this.error =
          err.error?.message || err.error?.Message || err.error || 'Invalid verification code.';

        // Instantly sync the UI
        this.cdr.detectChanges();

        // If the backend deleted the Redis key, kick them back to the login page
        if (this.error.includes('expired') || this.error.includes('log in again')) {
          this.toastService.error(this.error);
          this.router.navigate(['/'], {
            state: { mfaError: this.error },
          });
        }
      },
    });
  }
}
