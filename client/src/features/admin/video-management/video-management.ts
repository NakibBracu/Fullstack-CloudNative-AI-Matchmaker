import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { DemoVideoService } from '../../../core/services/demo-video-service';
import { ToastService } from '../../../core/services/toast-service';
import { ConfirmDialogService } from '../../../core/services/confirm-dialog-service';
import { DemoVideo, UpsertDemoVideo } from '../../../types/demo-video';

@Component({
  selector: 'app-video-management',
  imports: [FormsModule],
  templateUrl: './video-management.html',
  styleUrl: './video-management.css',
})
export class VideoManagement implements OnInit {
  protected videoService = inject(DemoVideoService);
  private toast = inject(ToastService);
  private confirmDialog = inject(ConfirmDialogService);

  protected videos = signal<DemoVideo[]>([]);
  protected editingId = signal<number | null>(null);
  protected saving = signal(false);
  protected form: UpsertDemoVideo = this.emptyForm();

  ngOnInit(): void {
    this.load();
  }

  load() {
    this.videoService.getAll().subscribe({
      next: (v) => {
        this.videos.set(v);
        // Pre-fill the next order number for a fresh (untouched) add form
        if (!this.editingId() && !this.form.title && !this.form.youTubeUrl) this.form = this.emptyForm();
      },
      error: () => this.toast.error('Failed to load videos'),
    });
  }

  edit(video: DemoVideo) {
    this.editingId.set(video.id);
    this.form = {
      title: video.title,
      description: video.description ?? '',
      youTubeUrl: this.videoService.watchUrl(video.youTubeVideoId),
      displayOrder: video.displayOrder,
      isPublished: video.isPublished,
    };
  }

  cancelEdit() {
    this.editingId.set(null);
    this.form = this.emptyForm();
  }

  save() {
    if (!this.form.title.trim() || !this.form.youTubeUrl.trim()) return;
    this.saving.set(true);

    const id = this.editingId();
    const request = id ? this.videoService.update(id, this.form) : this.videoService.create(this.form);

    request.subscribe({
      next: () => {
        this.toast.success(id ? 'Video updated' : 'Video added');
        this.cancelEdit();
        this.saving.set(false);
        this.load();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        // errorInterceptor re-throws model-validation errors as a string[] without toasting them;
        // plain-string 400s ("not a valid YouTube link") are already toasted there.
        if (Array.isArray(err)) this.toast.error(err.join(' '));
        else if (!(err instanceof HttpErrorResponse) || err.status !== 400) this.toast.error('Failed to save video');
      },
    });
  }

  togglePublished(video: DemoVideo) {
    this.videoService
      .update(video.id, {
        title: video.title,
        description: video.description,
        youTubeUrl: video.youTubeVideoId,
        displayOrder: video.displayOrder,
        isPublished: !video.isPublished,
      })
      .subscribe({
        next: (updated) => this.videos.update((list) => list.map((v) => (v.id === updated.id ? updated : v))),
      });
  }

  async remove(video: DemoVideo) {
    const ok = await this.confirmDialog.confirm(`Delete "${video.title}"?`);
    if (!ok) return;

    this.videoService.delete(video.id).subscribe({
      next: () => {
        this.videos.update((list) => list.filter((v) => v.id !== video.id));
        if (this.editingId() === video.id) this.cancelEdit();
        this.toast.success('Video deleted');
      },
    });
  }

  private emptyForm(): UpsertDemoVideo {
    const nextOrder = this.videos().reduce((max, v) => Math.max(max, v.displayOrder), 0) + 1;
    return { title: '', description: '', youTubeUrl: '', displayOrder: nextOrder, isPublished: true };
  }
}
