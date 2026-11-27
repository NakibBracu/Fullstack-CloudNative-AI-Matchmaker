import { Component, computed, inject, Input, OnInit, signal } from '@angular/core';
import { Register } from '../account/register/register';
import { User } from '../../types/user';
import { AccountService } from '../../core/services/account-service';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

@Component({
  selector: 'app-home',
  imports: [Register,RouterLink],
  templateUrl: './home.html',
  styleUrl: './home.css',
})
export class Home {

  protected registerMode = signal(false);
  protected accountService = inject(AccountService);
   protected ShowRegisterButtonOrNot = computed(() => {
    return !this.accountService.currentUser();
  });// as computed signal helps

  constructor() {
    // Links like /?register=true (e.g. from the About page) open the register form directly.
    // Subscribed (not a snapshot) so it still works when Angular reuses this component.
    inject(ActivatedRoute).queryParamMap
      .pipe(takeUntilDestroyed())
      .subscribe(params => {
        if (params.get('register') === 'true' && this.ShowRegisterButtonOrNot()) {
          this.registerMode.set(true);
        }
      });
  }

  showRegister(value:boolean) {
    this.registerMode.set(value);
  }
}
