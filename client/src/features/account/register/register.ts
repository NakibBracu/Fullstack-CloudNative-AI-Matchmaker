import { Component, inject, output, signal } from '@angular/core';
import { RegisterCreds } from '../../../types/user';
import {
  AbstractControl,
  FormBuilder,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  FormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
  AsyncValidatorFn
} from '@angular/forms';
import { AccountService } from '../../../core/services/account-service';
import { TextInput } from '../../../shared/text-input/text-input';
import { Router } from '@angular/router';
import { RecaptchaModule, RecaptchaFormsModule } from 'ng-recaptcha-2';
import { environment } from '../../../environments/environment';
import { ToastService } from '../../../core/services/toast-service';
// Add RxJS imports
import { map, catchError, switchMap, timer, of } from 'rxjs';

@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, TextInput, FormsModule, RecaptchaModule, RecaptchaFormsModule],
  templateUrl: './register.html',
  styleUrl: './register.css',
})
export class Register {
  protected creds = {} as RegisterCreds;
  cancelRegister = output<boolean>();
  protected showPassword = false;
  private accountService = inject(AccountService);
  private router = inject(Router);
  private fb = inject(FormBuilder);
  protected credentialsForm: FormGroup;
  protected profileForm: FormGroup;
  protected currentStep = signal(1);
  protected validationErrors = signal<string[]>([]);
  recaptchaToken: string | null = null;
  environment = environment; //pass environment variable to template for recaptcha site key
  protected toastService = inject(ToastService);

  constructor() {
    this.credentialsForm = this.fb.group({
      email: ['', [Validators.required, Validators.email],[this.validateEmailNotTaken()]],
      password: ['', [Validators.required, Validators.minLength(4)]],
      confirmPassword: [
        '',
        [Validators.required, Validators.minLength(4), this.matchValues('password')],
      ],
      displayName: ['', Validators.required],
    });

    this.profileForm = this.fb.group({
      gender: ['male', Validators.required],
      dateOfBirth: ['', Validators.required],
      city: ['', Validators.required],
      country: ['', Validators.required],
    });

    this.credentialsForm.controls['password'].valueChanges.subscribe(() => {
      this.credentialsForm.controls['confirmPassword'].updateValueAndValidity();
    });
  }

  // --- NEW ASYNC VALIDATOR ---
  validateEmailNotTaken(): AsyncValidatorFn {
    return (control: AbstractControl) => {
      // Don't run against empty inputs or invalid emails
      if (!control.value || control.hasError('email')) {
        return of(null); 
      }

      // Debounce: Wait 500ms after the user stops typing before calling the API
      return timer(500).pipe(
        switchMap(() => this.accountService.checkEmail(control.value)),
        map(res => {
          return res.isAvailable ? null : { emailTaken: true };
        }),
        catchError(err => {
          // If we hit the 5-requests-per-minute rate limit, show a toast but don't block the form.
          // We fail-open because the backend's POST /register will catch it anyway.
          if (err.status === 429) {
            this.toastService.warning('Checking paused to prevent spam. Please continue.');
          }
          return of(null); 
        })
      );
    };
  }

  matchValues(matchTo: string): ValidatorFn {
    return (control: AbstractControl): ValidationErrors | null => {
      const parent = control.parent;
      if (!parent) return null;

      const matchValue = parent.get(matchTo)?.value;
      return control.value === matchValue ? null : { passwordMismatch: true };
    };
  }

  nextStep() {
    if (this.credentialsForm.valid) {
      this.currentStep.update((prevStep) => prevStep + 1);
    }
  }

  prevStep() {
    this.currentStep.update((prevStep) => prevStep - 1);
  }

  getMaxDate() {
    const today = new Date();
    today.setFullYear(today.getFullYear() - 18);
    return today.toISOString().split('T')[0];
  }

  register() {
    if (this.profileForm.valid && this.credentialsForm.valid) {
      if (!this.recaptchaToken) {
        this.toastService.error('Please complete the reCAPTCHA.');
        return;
      }
      const formData = { ...this.credentialsForm.value, ...this.profileForm.value,recaptchaToken: this.recaptchaToken };
      this.accountService.register(formData).subscribe({
        next: () => {
          // this.router.navigateByUrl('/members');
         this.router.navigateByUrl('/account/check-email'); //because e-mail confirmation added
       //   this.router.navigateByUrl('/account/confirm-email'); //because e-mail confirmation added
       this.toastService.warning('Please check your email to confirm your account before logging in.');
        },
        error: (error) => {
          (console.log(error), this.validationErrors.set(error));
        },
      });
    }
  }

  cancel() {
    console.log('cancelled');
    this.cancelRegister.emit(false);
  }

  togglePassword() {
    this.showPassword = !this.showPassword;
  }

  resolved(captchaResponse: string | null): void {
    this.recaptchaToken = captchaResponse;
  }
}
