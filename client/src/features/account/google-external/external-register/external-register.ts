import { Component, inject, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, FormGroup, Validators, ReactiveFormsModule } from '@angular/forms';
import { AccountService } from '../../../../core/services/account-service';
import { TextInput } from '../../../../shared/text-input/text-input';

@Component({
  selector: 'app-external-register',
  standalone: true,
  imports: [ReactiveFormsModule, TextInput],
  templateUrl: './external-register.html',
  styleUrl: './external-register.css'
})
export class ExternalRegister implements OnInit {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private accountService = inject(AccountService);
  private fb = inject(FormBuilder);

  registerForm: FormGroup = new FormGroup({});
  tempToken = '';
  isLoading = false; // 1. Added loading state property

  ngOnInit() {
    this.route.queryParams.subscribe(params => {
      this.tempToken = params['token'];
      const email = params['email'];
      const name = params['name'];

      if (!this.tempToken || !email) {
        this.router.navigateByUrl('/');
        return;
      }

      this.initializeForm(email, name);
    });
  }

  initializeForm(email: string, name: string) {
    this.registerForm = this.fb.group({
      email: [{ value: email, disabled: true }],
      displayName: [name, Validators.required],
      gender: ['male', Validators.required],
      dateOfBirth: ['', Validators.required],
      city: ['', Validators.required],
      country: ['', Validators.required]
    });
  }

  getMaxDate() {
    const today = new Date();
    today.setFullYear(today.getFullYear() - 18);
    return today.toISOString().split('T')[0];
  }

  register() {
    if (this.registerForm.invalid) return;

    this.isLoading = true; // 2. Lock the button immediately upon valid submission

    const values = {
      ...this.registerForm.getRawValue(), 
      tempToken: this.tempToken
    };

    this.accountService.externalRegister(values).subscribe({
      next: () => {
        // Navigation takes over here, so the user won't see the spinner anymore
        this.router.navigateByUrl('/members');
      },
      error: err => {
        console.error(err);
        this.isLoading = false; // 3. Unlock the button so the user can fix the error and try again
      }
    });
  }
}