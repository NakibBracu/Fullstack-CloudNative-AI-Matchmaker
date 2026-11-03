import { Component, inject, ChangeDetectorRef } from '@angular/core'; // Added ChangeDetectorRef
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AccountService } from '../../../core/services/account-service';
import { Router } from '@angular/router';
import { CommonModule } from '@angular/common';
import { ToastService } from '../../../core/services/toast-service';
import { RecaptchaModule, RecaptchaFormsModule } from 'ng-recaptcha-2';
import { environment } from '../../../environments/environment';

@Component({
  selector: 'app-forgot-password',
  imports: [CommonModule, ReactiveFormsModule, RecaptchaModule, RecaptchaFormsModule],
  templateUrl: './forgot-password.html',
  styleUrl: './forgot-password.css',
})
export class ForgotPassword {
  private fb = inject(FormBuilder);
  private accountService = inject(AccountService);
  private router = inject(Router);
  private toastService = inject(ToastService);
  private cdr = inject(ChangeDetectorRef); // Injected ChangeDetectorRef

  recaptchaToken: string | null = null;
  environment = environment;

  form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
  });

  isLoading = false;
  error = '';

  onSubmit() {
    if (this.form.invalid) return;

    if (!this.recaptchaToken) {
      this.toastService.error('Please complete the reCAPTCHA.');
      return;
    }

    this.isLoading = true;

    this.accountService.generateOtp(this.form.getRawValue().email, this.recaptchaToken).subscribe({
      next: (res) => {
        this.router.navigate(['/verify-otp'], {
          state: { challengeId: res.challengeId },
        });
      },
      error: (err) => {
        // Removed setTimeout, using direct state change
        this.isLoading = false;

        if (err.status === 429) {
          this.error = 'Too many attempts. Please wait 10 minutes and try again.';
        } else {
          this.error = 'Failed to send OTP. Please try again.';
        }

        // Force Angular to process these specific changes immediately
        this.cdr.detectChanges();

        // Optional: Reset recaptcha here if you want them to solve it again after a failure
         window.grecaptcha.reset();
      },
    });
  }

  resolved(captchaResponse: string | null): void {
    this.recaptchaToken = captchaResponse;
  }
}
