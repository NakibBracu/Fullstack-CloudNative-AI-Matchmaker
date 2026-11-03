import { Injectable, signal } from '@angular/core';

@Injectable({
  providedIn: 'root'
})
export class SidebarService {
  // Using Angular Signals for modern, reactive state management
  isOpen = signal<boolean>(false);

  toggle() {
    this.isOpen.update(state => !state);
  }

  close() {
    this.isOpen.set(false);
  }
}
