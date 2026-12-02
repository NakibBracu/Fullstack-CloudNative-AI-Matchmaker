import { Route } from '@angular/router';
import { routes } from './app.routes';

// Every page must set a browser tab title. Without one, the tab shows only "Matchmaking";
// before AppTitleStrategy existed it kept the previous page's title instead (the
// "About the engineer" on /members bug). Redirects and the auth-guard wrapper have no page.
function routesMissingTitle(list: Route[], parent = ''): string[] {
  return list.flatMap((route) => {
    const path = [parent, route.path].filter(Boolean).join('/') || '/';
    // A leaf page; a parent with children (members/:id) gets its title from the active child.
    const isPage = !!(route.component || route.loadComponent) && !route.children?.length;
    const missing = isPage && !route.redirectTo && route.title === undefined ? [path] : [];
    return [...missing, ...routesMissingTitle(route.children ?? [], path)];
  });
}

describe('app routes', () => {
  it('give every page a title', () => {
    expect(routesMissingTitle(routes)).toEqual([]);
  });

  // members/:id itself has no title on purpose: its child tabs (Profile, Photos, Messages) set it.
  it('let the member detail tabs provide the title', () => {
    const detail = routes.flatMap((r) => r.children ?? []).find((r) => r.path === 'members/:id');
    expect(detail?.children?.filter((c) => !c.redirectTo).every((c) => !!c.title)).toBeTrue();
  });
});
