import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { DemoVideo, UpsertDemoVideo } from '../../types/demo-video';

/** YouTube ids are exactly 11 chars of [A-Za-z0-9_-]. Checked again here before anything goes into an iframe. */
export const YOUTUBE_ID_PATTERN = /^[A-Za-z0-9_-]{11}$/;

@Injectable({
  providedIn: 'root',
})
export class DemoVideoService {
  private http = inject(HttpClient);
  private baseUrl = environment.apiUrl + 'demo-videos';

  /** Public: published videos only. */
  getPublished() {
    return this.http.get<DemoVideo[]>(this.baseUrl);
  }

  /** Admin: includes unpublished drafts. */
  getAll() {
    return this.http.get<DemoVideo[]>(`${this.baseUrl}/all`);
  }

  create(video: UpsertDemoVideo) {
    return this.http.post<DemoVideo>(this.baseUrl, video);
  }

  update(id: number, video: UpsertDemoVideo) {
    return this.http.put<DemoVideo>(`${this.baseUrl}/${id}`, video);
  }

  delete(id: number) {
    return this.http.delete(`${this.baseUrl}/${id}`);
  }

  thumbnailUrl(videoId: string) {
    return YOUTUBE_ID_PATTERN.test(videoId) ? `https://i.ytimg.com/vi/${videoId}/hqdefault.jpg` : '';
  }

  watchUrl(videoId: string) {
    return `https://www.youtube.com/watch?v=${videoId}`;
  }
}
