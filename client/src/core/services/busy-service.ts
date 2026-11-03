import { Injectable, signal } from '@angular/core';

@Injectable({
  providedIn: 'root'
})
export class BusyService {
  busyRequestCount = signal(0);

  busy() {
    // Wrapping this ensures it never clashes with Angular's view checking
    setTimeout(() => {
      this.busyRequestCount.update(current => current + 1);
    });
  }

  idle() {
    setTimeout(() => {
      this.busyRequestCount.update(count => {
        const newCount = count - 1;
        return newCount <= 0 ? 0 : newCount;
      });
    });
  }
}