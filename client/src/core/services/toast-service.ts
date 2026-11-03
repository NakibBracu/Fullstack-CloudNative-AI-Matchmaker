import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';

@Injectable({
  providedIn: 'root',
})
export class ToastService {
  private router = inject(Router);
  constructor() {
    this.createToastContainer();
  }

  private createToastContainer() {
    if (!document.getElementById('toast-container')) {
      const container = document.createElement('div');
      container.id = 'toast-container';
      container.className = 'toast toast-bottom toast-end z-50';
      document.body.appendChild(container);
    }
  }

  private createToastElement(
    message: string,
    alertClass: string,
    duration = 5000,
    avatar?: string,
    route?: string,
  ) {
    const toastContainer = document.getElementById('toast-container');
    if (!toastContainer) return;

    const toast = document.createElement('div');
    toast.classList.add(
      'alert',
      alertClass,
      'shadow-lg',
      'flex',
      'items-center',
      'gap-3',
      'cursor-pointer',
    );

    if (route) {
      toast.addEventListener('click', () => {
        this.router.navigateByUrl(route);
      });
    }

    // 1. Securely add Avatar (if exists)
    if (avatar) {
      const img = document.createElement('img');
      img.src = avatar; // The browser treats this strictly as a URL, not executable HTML
      img.alt = 'Avatar';
      img.className = 'w-10 h-10 rounded-full';
      toast.appendChild(img);
    }

    // 2. Securely add Message Text
    const span = document.createElement('span');
    span.textContent = message; // textContent automatically escapes all HTML tags safely
    toast.appendChild(span);

    // 3. Securely add Close Button
    const button = document.createElement('button');
    button.className = 'ml-4 btn btn-sm btn-ghost';
    button.textContent = 'x';

    // Add click event to close button
    button.addEventListener('click', (e) => {
      e.stopPropagation(); // Prevents the route click event from firing when closing
      toast.remove();
    });
    toast.appendChild(button);

    // Append toast to container
    toastContainer.appendChild(toast);

    // Auto remove after duration
    setTimeout(() => {
      if (toastContainer.contains(toast)) {
        toast.remove();
      }
    }, duration);
  }

  success(message: string, duration?: number, avatar?: string, route?: string) {
    this.createToastElement(message, 'alert-success', duration, avatar, route);
  }

  error(message: string, duration?: number, avatar?: string, route?: string) {
    this.createToastElement(message, 'alert-error', duration, avatar, route);
  }

  warning(message: string, duration?: number, avatar?: string, route?: string) {
    this.createToastElement(message, 'alert-warning', duration, avatar, route);
  }

  info(message: string, duration?: number, avatar?: string, route?: string) {
    this.createToastElement(message, 'alert-info', duration, avatar, route);
  }
}
