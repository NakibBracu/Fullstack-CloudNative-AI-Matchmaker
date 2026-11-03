import { Component, inject, signal } from '@angular/core';
import { LikesService } from '../../core/services/likes-service';
import { Member } from '../../types/member';
import { MemberCard } from '../members/member-card/member-card';
import { PaginatedResult } from '../../types/pagination';
import { Paginator } from '../../shared/paginator/paginator';

@Component({
  selector: 'app-lists',
  imports: [MemberCard, Paginator],
  templateUrl: './lists.html',
  styleUrl: './lists.css',
})
export class Lists {
  private likeService = inject(LikesService);
  protected paginatedResult = signal<PaginatedResult<Member> | null>(null);
  protected members = signal<Member[]>([]);
  protected predicate = 'liked';
  protected pageNumber = 1;
  protected pageSize = 5;

  tabs = [
    { label: 'Liked', value: 'liked' },
    { label: 'Liked By', value: 'likedBy' },
    { label: 'Mutual', value: 'mutual' },
  ];

  ngOnInit(): void {
    this.loadLikes();
  }

  setPredicate(predicate: string) {
    if (this.predicate !== predicate) {
      this.predicate = predicate;
      this.pageNumber = 1; // Reset to the first page when changing predicate
      this.loadLikes();
    }
  }

  loadLikes() {
    this.likeService.getLikes(this.predicate, this.pageNumber, this.pageSize).subscribe({
      next: (response) => {
        this.paginatedResult.set(response);
      },
    });
  }

  onPageChange(event: { pageNumber: number; pageSize: number }) {
    this.pageNumber = event.pageNumber;
    this.pageSize = event.pageSize;
    this.loadLikes();
  }

  // Add this method inside your Lists class
  onLikeToggled(member: Member) {
    // Remove the member from the UI immediately if on 'liked' OR 'mutual' tab
    if (this.predicate === 'liked' || this.predicate === 'mutual') {
      const currentResult = this.paginatedResult();
      if (currentResult) {
        // Filter out the unliked member
        currentResult.items = currentResult.items.filter((m) => m.id !== member.id);

        // Update the signal with the modified array
        this.paginatedResult.set({ ...currentResult });
      }
    }
  }
}
