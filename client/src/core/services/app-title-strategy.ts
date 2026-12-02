import { effect, inject, Injectable, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { UnreadMessagesService } from './unread-messages-service';

export const APP_NAME = 'Matchmaking';

/**
 * Builds the browser tab title: "(3) Matches | Matchmaking".
 *
 * Angular's default strategy only updates the title when the new route has a `title`, so a
 * route without one kept the previous page's title (e.g. "About the engineer" on /members).
 * Here a route without a title falls back to the app name instead.
 *
 * The unread count only ever shows a number, never a sender or message text, because the
 * title is visible in browser history, bookmarks and screen shares.
 */
@Injectable({ providedIn: 'root' })
export class AppTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly unread = inject(UnreadMessagesService);
  private readonly pageTitle = signal<string | undefined>(undefined);

  constructor() {
    super();
    // Re-render when either the page or the unread count changes.
    effect(() => {
      const page = this.pageTitle();
      const unread = this.unread.label();
      const base = page ? `${page} | ${APP_NAME}` : APP_NAME;
      this.title.setTitle(unread ? `(${unread}) ${base}` : base);
    });
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.pageTitle.set(this.buildTitle(snapshot));
  }
}
