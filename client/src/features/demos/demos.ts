import { Component, computed, HostListener, inject, OnInit, signal } from '@angular/core';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { DemoVideoService, YOUTUBE_ID_PATTERN } from '../../core/services/demo-video-service';
import { DemoVideo } from '../../types/demo-video';

@Component({
  selector: 'app-demos',
  imports: [],
  templateUrl: './demos.html',
  styleUrl: './demos.css',
})
export class Demos implements OnInit {
  protected videoService = inject(DemoVideoService);
  private sanitizer = inject(DomSanitizer);

  protected videos = signal<DemoVideo[]>([]);
  protected loading = signal(true);
  protected loadFailed = signal(false);
  protected activeVideo = signal<DemoVideo | null>(null);

  /**
   * Built only from a validated 11-char id on a fixed youtube-nocookie origin,
   * so bypassing Angular's resource-URL sanitizer here is safe.
   */
  protected embedUrl = computed<SafeResourceUrl | null>(() => {
    const v = this.activeVideo();
    if (!v || !YOUTUBE_ID_PATTERN.test(v.youTubeVideoId)) return null;
    return this.sanitizer.bypassSecurityTrustResourceUrl(
      `https://www.youtube-nocookie.com/embed/${v.youTubeVideoId}?autoplay=1&rel=0&modestbranding=1`,
    );
  });

  ngOnInit(): void {
    this.videoService.getPublished().subscribe({
      next: (videos) => {
        this.videos.set(videos);
        this.loading.set(false);
      },
      error: () => {
        this.loadFailed.set(true);
        this.loading.set(false);
      },
    });
  }

  open(video: DemoVideo) {
    this.activeVideo.set(video);
  }

  /** Removing the iframe from the DOM is what actually stops playback. */
  close() {
    this.activeVideo.set(null);
  }

  @HostListener('document:keydown.escape')
  onEscape() {
    if (this.activeVideo()) this.close();
  }
}
