import { Component, inject, signal, OnInit } from '@angular/core';
import { MemberService } from '../../../core/services/member-service';
import { AccountService } from '../../../core/services/account-service';
import { ToastService } from '../../../core/services/toast-service';
import { PhotoForApprovalDto } from '../../../types/pagination';
import { AdminService } from '../../../core/services/admin-service';

@Component({
  selector: 'app-photo-management',
  standalone: true,
  templateUrl: './photo-management.html',
  styleUrl: './photo-management.css',
})
export class PhotoManagement implements OnInit {
  protected memberService = inject(MemberService);
  protected accountService = inject(AccountService);
  protected adminService = inject(AdminService);
  private toastService = inject(ToastService);

  // State signals
  protected photos = signal<PhotoForApprovalDto[]>([]);
  protected nextCursor = signal<string | null>(null);
  protected loading = signal(false);

  ngOnInit(): void {
    this.loadPhotos();
  }

  loadPhotos() {
    if (this.loading()) return;
    this.loading.set(true);

    this.adminService.getMemberUnApprovedPhotos(this.nextCursor()).subscribe({
      next: (response) => {
        // Append new items to the existing array
        this.photos.update(currentPhotos => [...currentPhotos, ...response.items]);
        
        // Store the next cursor marker
        this.nextCursor.set(response.nextCursor);
      },
      error: (err) => {
        this.toastService.error('Failed to load photos');
        console.error(err);
      },
      complete: () => {
        this.loading.set(false);
      },
    });
  }

  deletePhoto(photoId: number) {
    this.memberService.deletePhotosbyAdminOrModerator(photoId).subscribe({
      next: () => {
        this.photos.update((photos) => photos.filter((p) => p.id !== photoId));
      },
    });
  }

  approvePhoto(photoId: number) {
    this.memberService.approvePhotosbyAdminOrModerator(photoId).subscribe({
      next: (response) => {
        this.toastService.success(response.message || 'Photo approved');
        this.photos.update((photos) => photos.filter((p) => p.id !== photoId));
      },
      error: (error) => {
        this.toastService.error(error.error?.message ?? 'Failed to approve photo');
        this.photos.update((photos) => photos.filter((p) => p.id !== photoId));
      },
    });
  }
}