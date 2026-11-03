import { Component, inject, ChangeDetectorRef, OnInit, OnDestroy } from '@angular/core';
import { Router } from '@angular/router';
import { AccountService } from '../../../core/services/account-service';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { ToastService } from '../../../core/services/toast-service';
import { PresenceService } from '../../../core/services/presence-service';

@Component({
  selector: 'app-setup-mfa',
  imports: [FormsModule],
  templateUrl: './setup-mfa.html',
  styleUrl: './setup-mfa.css',
})
export class SetupMfa implements OnInit, OnDestroy{
  private router = inject(Router);
  private accountService = inject(AccountService);
  private cdr = inject(ChangeDetectorRef);
  private toast = inject(ToastService);
  private presenceService = inject(PresenceService);

  step = 1;
  phoneNumber = '';
  otpCode = '';
  challengeId = '';
  errorMessage = '';
  isLoading = false;

  ngOnInit() {
    console.log('Hub Connection Status:', this.presenceService.hubConnection?.state);
    // Listen for background job success
    this.presenceService.hubConnection?.on('OtpDeliverySuccess', (message: string) => {
      this.toast.success(message);
    });

    // Listen for background job failure
    this.presenceService.hubConnection?.on('OtpDeliveryFailed', (message: string) => {
      this.toast.error(message);
      
      // If the SMS failed to send, kick the user back to step 1 to fix their number
      this.step = 1;
      this.otpCode = '';
      this.challengeId = '';
      this.cdr.detectChanges();
    });
  }

  ngOnDestroy() {
    // Clean up listeners when component is destroyed to prevent memory leaks
    this.presenceService.hubConnection?.off('OtpDeliverySuccess');
    this.presenceService.hubConnection?.off('OtpDeliveryFailed');
  }

  requestOtp() {
    this.isLoading = true;
    this.errorMessage = '';

    // CHANGED: Now using the Idempotent method from AccountService
    this.accountService.requestMfaSetup(this.phoneNumber).subscribe({
      next: (response: any) => {
        const data = response.body ?? response.data ?? response;

        this.isLoading = false;
        this.challengeId = data.challengeId;
        this.step = 2;
        this.cdr.detectChanges(); // Synchronous UI update
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading = false;
        this.errorMessage =
          err.error?.message || err.error?.Message || err.error || 'Failed to send OTP';
        this.cdr.detectChanges(); // Synchronous UI update
      },
    });
  }

  verifyOtp() {
    this.isLoading = true;
    this.errorMessage = '';

    // CHANGED: Now using the Idempotent method from AccountService
    this.accountService.verifyMfaSetup(this.challengeId, this.otpCode, this.phoneNumber).subscribe({
      next: () => {
        // We do not reset isLoading or call detectChanges here because the component is being destroyed during routing
        // NOTE: accountService.setCurrentUser() is already handled automatically inside the service's `tap` operator!
        
        this.toast.success('MFA setup successful! You are now logged in.');
        this.router.navigate(['/members']);
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading = false;
        this.errorMessage =
          err.error?.message || err.error?.Message || err.error || 'Invalid OTP code';

        this.cdr.detectChanges(); // Synchronous UI update to prevent NG0100

        // If backend deletes the Redis key, reset the UI back to phone number entry
        if (
          this.errorMessage.includes('expired') ||
          this.errorMessage.includes('request a new one')
        ) {
          this.toast.error(this.errorMessage);
          this.step = 1;
          this.otpCode = '';
          this.challengeId = '';
          this.cdr.detectChanges(); // Sync the step reset
        }
      },
    });
  }
}