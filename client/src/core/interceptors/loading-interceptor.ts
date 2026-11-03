import { HttpEvent, HttpInterceptorFn, HttpParams } from '@angular/common/http';
import { BusyService } from '../services/busy-service';
import { inject } from '@angular/core';
import { delay, finalize, of, tap } from 'rxjs';

const cache = new Map<string, HttpEvent<unknown>>();

export const loadingInterceptor: HttpInterceptorFn = (req, next) => {
  const busyService = inject(BusyService);

  const generateCacheKey = (url: string, params: HttpParams): string => {
    const paramString = params
      .keys()
      .map((key) => `${key}=${params.get(key)}`)
      .join('&');

    return paramString ? `${url}?${paramString}` : url;
  };

  const invalidateCache = (urlPattern: string) => {
    for (const key of cache.keys()) {
      if (key.includes(urlPattern)) {
        cache.delete(key);
        console.log(`Cache invalidated for: ${key}`);
      }
    }
  };

  const cacheKey = generateCacheKey(req.url, req.params);

  //toggleLike
  if (req.method.includes('POST') && req.url.includes('/likes')) {
    invalidateCache('/likes');
  }

  //sendMessage
  if (req.method.includes('POST') && req.url.includes('/messages')) {
    invalidateCache('/messages');
  }

  // reply to support ticket
  if (req.method === 'POST' && req.url.includes('/support') && req.url.includes('/reply')) {
    invalidateCache('/support/open-tickets');
  }

  // logout
  if (req.method.includes('POST') && req.url.includes('/logout')) {
    cache.clear();
  }

  if (req.method === 'GET') {
    const cachedResponse = cache.get(cacheKey);
    if (cachedResponse) {
      return of(cachedResponse);
    }
  }

  // Modified GET check: Bypass cache for open-tickets
  if (req.method === 'GET') {
    const isBypassedUrl = req.url.includes('/support/open-tickets');

    if (!isBypassedUrl) {
      const cachedResponse = cache.get(cacheKey);
      if (cachedResponse) {
        return of(cachedResponse);
      }
    }
  }

  busyService.busy();
  return next(req).pipe(
    delay(500), //for demo purposes
    tap((response) => {
      // Modified tap: Only save to cache if it's NOT a bypassed URL
      if (!req.url.includes('/support/open-tickets')) {
        cache.set(cacheKey, response);
      }
    }),
    finalize(() => {
      busyService.idle();
    }),
  );
};
