import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Register } from '../features/account/register/register';
import { AccountService } from '../core/services/account-service';

@Component({
  selector: 'app-learn-more',
  imports: [RouterLink, Register],
  templateUrl: './learn-more.html',
  styleUrl: './learn-more.css',
})
export class LearnMore {
  protected registerMode = signal(false);
  protected accountService = inject(AccountService);

  showRegister(value: boolean) {
    this.registerMode.set(value);
  }
}
