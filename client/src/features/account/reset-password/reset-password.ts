import { Component, inject } from '@angular/core';
import { AccountService } from '../../../core/services/account-service';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { CommonModule } from '@angular/common';
import { ToastService } from '../../../core/services/toast-service';

@Component({
  selector: 'app-reset-password',
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './reset-password.html',
  styleUrl: './reset-password.css'
})
export class ResetPassword {
private fb = inject(FormBuilder);
  private accountService = inject(AccountService);
  private toastService = inject(ToastService);
  private router = inject(Router);

  form = this.fb.nonNullable.group({
    password: ['', [Validators.required, Validators.minLength(6)]]
  });

  isLoading = false;
  // Added property to track password visibility
  showPassword = false;

  onSubmit() {
    if (this.form.invalid) return;
    this.isLoading = true;

    this.accountService.resetPassword(this.form.getRawValue().password).subscribe({
      next: () => {
        this.accountService.clearResetSession(); // Critical cleanup
        // Route to login and optionally pass a success flag
        this.router.navigate(['']); //navigate to home page with tab
        this.toastService.success('Password reset successfully.');
      },
      error: () => {
        this.isLoading = false;
        this.toastService.error('Failed to reset password.');
      }
    });
  }
}
