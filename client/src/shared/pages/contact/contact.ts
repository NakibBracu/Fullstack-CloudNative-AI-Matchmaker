import { ChangeDetectorRef, Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SupportService } from '../../../core/services/support-service';
import { ToastService } from '../../../core/services/toast-service';
import { environment } from '../../../environments/environment';
import { RecaptchaFormsModule, RecaptchaModule } from 'ng-recaptcha-2';

@Component({
  selector: 'app-contact',
  imports: [ReactiveFormsModule, RecaptchaModule, RecaptchaFormsModule],
  templateUrl: './contact.html',
  styleUrl: './contact.css',
})
export class Contact {
  private fb = inject(FormBuilder);
  private supportService = inject(SupportService);
  private toastService = inject(ToastService);
  private cdr = inject(ChangeDetectorRef);

  environment = environment;
  recaptchaToken: string | null = null;
  isLoading = false;
  isSuccess = false; // Used to show a success message after submission

  form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    subject: ['', Validators.required],
    message: ['', [Validators.required, Validators.minLength(10)]],
  });

  resolved(captchaResponse: string | null): void {
    this.recaptchaToken = captchaResponse;
  }

  onSubmit() {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    if (!this.recaptchaToken) {
      this.toastService.error('Please complete the reCAPTCHA to verify you are human.');
      return;
    }

    this.isLoading = true;

    const payload = {
      ...this.form.getRawValue(),
      recaptchaToken: this.recaptchaToken,
    };

    this.supportService.submitTicket(payload).subscribe({
      next: (res) => {
        this.isLoading = false;
        this.isSuccess = true;
        this.toastService.success(`Ticket ${res.ticketNumber} submitted successfully!`);
        this.cdr.detectChanges();
      },
      error: (err) => {
        this.isLoading = false;
        this.toastService.error('Failed to submit ticket. Please try again.');

        // Reset recaptcha so they can try again
        if (window.grecaptcha) {
          window.grecaptcha.reset();
        }
        this.recaptchaToken = null;
        this.cdr.detectChanges();
      },
    });
  }

  resetForm() {
    this.isSuccess = false;
    this.form.reset();
    this.recaptchaToken = null;
  }
}
