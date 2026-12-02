import { HttpClient, HttpContext } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { environment } from '../../environments/environment';
import { BACKGROUND_REQUEST } from '../interceptors/http-context';

/**
 * Holds the number of unread messages for the logged-in user.
 * The navbar badge and the "(3)" prefix in the browser tab title both read from `count`,
 * so they always show the same number.
 *
 * PresenceService starts/stops it with the presence hub (login/logout), and bumps it
 * when a "NewMessageReceived" event arrives. Opening a thread re-fetches it from the server,
 * because the server is the source of truth for what has been read.
 */
@Injectable({
  providedIn: 'root',
})
export class UnreadMessagesService {
  private http = inject(HttpClient);
  private baseUrl = environment.apiUrl;
  private active = false;

  readonly count = signal(0);
  /** What to display: "9+" for large numbers, '' when there is nothing unread. */
  readonly label = computed(() => {
    const n = this.count();
    if (n <= 0) return '';
    return n > 9 ? '9+' : String(n);
  });

  constructor() {
    // A message may have been read in another tab: re-sync when the user comes back to this one.
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'visible') this.refresh();
    });
  }

  start() {
    this.active = true;
    this.refresh();
  }

  stop() {
    this.active = false;
    this.count.set(0);
  }

  increment() {
    if (this.active) this.count.update((n) => n + 1);
  }

  refresh() {
    if (!this.active) return;
    const context = new HttpContext().set(BACKGROUND_REQUEST, true);
    this.http.get<number>(this.baseUrl + 'messages/unread-count', { context }).subscribe({
      next: (n) => {
        if (this.active) this.count.set(n);
      },
      // A failed background refresh shouldn't bother the user; the next event or refresh fixes it.
      error: () => {},
    });
  }
}
