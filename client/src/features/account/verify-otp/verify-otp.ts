import { Component, inject, ChangeDetectorRef } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AccountService } from '../../../core/services/account-service';
import { Router } from '@angular/router';
import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ToastService } from '../../../core/services/toast-service';

@Component({
  selector: 'app-verify-otp',
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './verify-otp.html',
  styleUrl: './verify-otp.css',
})
export class VerifyOtp {
  private fb = inject(FormBuilder);
  private accountService = inject(AccountService);
  private router = inject(Router);
  private cdr = inject(ChangeDetectorRef);
  private toastService = inject(ToastService); // Injected ToastService

  private challengeId = history.state.challengeId;

  form = this.fb.nonNullable.group({
    otp: ['', [Validators.required, Validators.minLength(6), Validators.maxLength(6)]],
  });

  isLoading = false;
  error = '';

  constructor() {
    if (!this.challengeId) {
      this.router.navigate(['/forgot-password']);
    }
  }

  onSubmit() {
    if (this.form.invalid) return;

    this.isLoading = true;
    this.error = '';

    this.accountService.verifyOtp(this.challengeId, this.form.getRawValue().otp).subscribe({
      next: (res) => {
        this.accountService.saveResetSession(res.resetToken, res.email);
        this.router.navigate(['/reset-password']);
      },
      error: (err: HttpErrorResponse) => {
        // 1. Update all state variables synchronously first
        this.isLoading = false;
        this.error = err.error?.error || err.error?.Error || err.error?.message || 'Invalid code.';

        // 2. Force Angular to instantly sync the UI with these new values
        // This stops the NG0100 error dead in its tracks.
        this.cdr.detectChanges();

        // 3. Perform routing AFTER the UI has successfully synced
        if (this.error.includes('expired') || this.error.includes('request a new one')) {
          this.toastService.error(this.error);
          this.router.navigate(['/forgot-password']);
        }
      },
    });
  }
}
