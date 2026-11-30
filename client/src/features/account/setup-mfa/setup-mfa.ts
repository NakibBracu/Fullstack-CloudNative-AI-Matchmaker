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

  // MFA SMS is delivered through a Bangladeshi gateway (BulkSMSBD), so only BD mobile numbers work.
  // Must match the regex on SetupMfaRequestDto / SetupMfaVerifyDto in the API.
  private readonly bdMobileRegex = /^(?:\+?880|0)1[3-9]\d{8}$/;
  readonly bdOnlyMessage =
    'MFA currently supports Bangladeshi mobile numbers only (e.g. 01XXXXXXXXX or +8801XXXXXXXXX).';

  requestOtp() {
    this.errorMessage = '';

    // Allow users to type spaces or dashes, e.g. "017 1234-5678"
    const normalized = this.phoneNumber.replace(/[\s-]/g, '');
    if (!this.bdMobileRegex.test(normalized)) {
      this.toast.warning(this.bdOnlyMessage);
      this.errorMessage = this.bdOnlyMessage;
      this.cdr.detectChanges();
      return;
    }
    this.phoneNumber = normalized;

    this.isLoading = true;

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
        // The error interceptor turns ASP.NET validation errors (e.g. the BD-number rule) into a string[]
        this.errorMessage = Array.isArray(err)
          ? err.join(' ')
          : err.error?.message || err.error?.Message || err.error || 'Failed to send OTP';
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