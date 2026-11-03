// Add ChangeDetectorRef to your imports
import { Component, DestroyRef, inject, ChangeDetectorRef } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  FormGroup,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { AccountService } from '../core/services/account-service';
import { Router } from '@angular/router';
import { ChangePasswordResponse } from '../types/changePassword';
import { ReactiveFormsModule } from '@angular/forms';
import { timer } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

@Component({
  selector: 'app-change-password',
  imports: [ReactiveFormsModule],
  templateUrl: './change-password.html',
  styleUrl: './change-password.css',
})
export class ChangePassword {
  changePasswordForm: FormGroup;

  showCurrentPassword = false;
  showNewPassword = false;
  showConfirmPassword = false;

  isSubmitting = false;

  errorMessage = '';
  successMessage = '';
  private destroyRef = inject(DestroyRef);

  countdown = 5;

  constructor(
    private fb: FormBuilder,
    private accountService: AccountService,
    private router: Router,
    private cdr: ChangeDetectorRef // <-- 1. Inject ChangeDetectorRef here
  ) {
    this.changePasswordForm = this.fb.group(
      {
        currentPassword: ['', Validators.required],
        newPassword: [
          '',
          [
            Validators.required,
            Validators.minLength(6),
            Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z]).*$/),
          ],
        ],
        confirmPassword: ['', Validators.required],
      },
      {
        validators: this.passwordMatchValidator,
      },
    );
  }

  passwordMatchValidator(control: AbstractControl): ValidationErrors | null {
    const newPassword = control.get('newPassword')?.value;
    const confirmPassword = control.get('confirmPassword')?.value;

    if (!newPassword || !confirmPassword) {
      return null;
    }

    return newPassword === confirmPassword ? null : { passwordMismatch: true };
  }

  onSubmit(): void {
    this.errorMessage = '';
    this.successMessage = '';

    if (this.changePasswordForm.invalid) {
      this.changePasswordForm.markAllAsTouched();
      return;
    }

    const model = {
      currentPassword: this.changePasswordForm.value.currentPassword,
      newPassword: this.changePasswordForm.value.newPassword,
    };

    this.isSubmitting = true;

    this.accountService.changePassword(model).subscribe({
      next: (response: ChangePasswordResponse) => {
        this.isSubmitting = false;
        this.successMessage = response.message;

        this.changePasswordForm.reset({
          currentPassword: '',
          newPassword: '',
          confirmPassword: '',
        });

        this.showCurrentPassword = false;
        this.showNewPassword = false;
        this.showConfirmPassword = false;
        this.countdown = 5;
        
        timer(0, 1000)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe((seconds) => {
            this.countdown = 5 - seconds;
            if (this.countdown === 0) {
              this.goBack();
            }
          });
          
        this.cdr.detectChanges(); // <-- Tell Angular to update UI on success
      },

      error: (error) => {
        console.error("Component caught error:", error); // <-- 2. Log this to see exactly what reaches the component
        
        this.isSubmitting = false;

        if (Array.isArray(error)) {
          this.errorMessage = error.join(' ');
        } 
        else {
          this.errorMessage = typeof error === 'string' 
            ? error 
            : 'Unable to change your password. Please try again.';
        }
        
        this.cdr.detectChanges(); // <-- 3. FORCE Angular to update the UI and unfreeze the button
      },
    });
  }

  goBack(): void {
    this.router.navigate(['/']);
  }
}