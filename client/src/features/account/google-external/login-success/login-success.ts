import { Component, inject, OnInit } from '@angular/core';
import { Router } from '@angular/router'; // ActivatedRoute is no longer needed
import { AccountService } from '../../../../core/services/account-service';
import { ToastService } from '../../../../core/services/toast-service';

@Component({
  selector: 'app-login-success',
  imports: [],
  templateUrl: './login-success.html',
  styleUrl: './login-success.css',
})
export class LoginSuccess implements OnInit {
  private router = inject(Router);
  private accountService = inject(AccountService);
  private toastService = inject(ToastService);

  ngOnInit() {
    // 1. Call the service which now automatically checks the HttpOnly cookie via the /me endpoint
    this.accountService.setCurrentUserFromExternalAuth().subscribe({
      next: () => {
        // 2. Wait 1.5 seconds (1500ms) so the user actually sees the spinner
        setTimeout(() => {
          this.router.navigateByUrl('/members');
        }, 1500); 
      },
      error: (err) => {
        // Handle error (e.g., cookie missing, expired, or server issue)
        console.error('External login verification failed:', err);
        this.toastService.error('Login failed. Please try again.');
        this.router.navigateByUrl('/');
      }
    });
  }
}