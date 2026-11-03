import { Component, inject, OnInit, signal } from '@angular/core';
import { MessageService } from '../../core/services/message-service';
import { PaginatedResult } from '../../types/pagination';
import { Message } from '../../types/message';
import { Paginator } from "../../shared/paginator/paginator";
import { RouterLink } from "@angular/router";
import { DatePipe } from '@angular/common';
import { ConfirmDialogService } from '../../core/services/confirm-dialog-service';

@Component({
  selector: 'app-messages',
  imports: [Paginator, RouterLink,DatePipe],
  templateUrl: './messages.html',
  styleUrl: './messages.css',
})
export class Messages implements OnInit {
  private messageService = inject(MessageService);
  private confirmDialog = inject(ConfirmDialogService);
  protected container = 'Inbox';
  protected fetchedContainer = 'Inbox';
  protected pageNumber = 1;
  protected pageSize = 10;
  protected paginatedMessages = signal<PaginatedResult<Message> | null>(null);

  tabs = [
    { label: 'Inbox', value: 'Inbox' },
    { label: 'Outbox', value: 'Outbox' }
  ];

  ngOnInit(): void {
    this.loadMessages();
  }

  loadMessages() {
    this.messageService.getMessages(this.container, this.pageNumber, this.pageSize).subscribe({
      next: (response) => {
        this.paginatedMessages.set(response);
        this.fetchedContainer = this.container; // Update the fetched container after successful load
      },
      error: (error) => {
        console.error('Error loading messages:', error);
      },
    });
  }

  async confirmDelete(event: Event, id: string){
    // full explanation video: https://youtu.be/yNiTupXLtx4
    event.stopPropagation();
    const ok = await this.confirmDialog.confirm('Are you sure you want to delete this message?');
    if(ok) this.deleteMessage(id);
  }

  deleteMessage( id: string): void {
  this.messageService.deleteMessage(id).subscribe({
    next: () => {
      this.paginatedMessages.update((prev) => {
        if (!prev || !prev.metadata) return prev;

        const newItems = prev.items.filter(m => m.id !== id);

        const updatedTotalCount = prev.metadata.totalCount - 1;

        const updatedTotalPages = Math.max(
          1,
          Math.ceil(updatedTotalCount / prev.metadata.pageSize)
        );

        const updatedCurrentPage = Math.min(
          prev.metadata.currentPage,
          updatedTotalPages
        );

        return {
          items: newItems,
          metadata: {
            ...prev.metadata,
            totalCount: updatedTotalCount,
            totalPages: updatedTotalPages,
            currentPage: updatedCurrentPage
          }
        };
      });
    },

    error: (err) => {
      console.error('Delete failed:', err);
    }
  });
}

  get isInbox(){ // Helper method to determine if the current container is 'Inbox'
    return this.fetchedContainer === 'Inbox';
  }

  setContainer(container: string) {
    this.container = container;
    this.pageNumber = 1; // Reset to the first page when changing container
    this.loadMessages();
  }

  onPageChange(event: {pageNumber: number, pageSize: number}){
    this.pageNumber = event.pageNumber;
    this.pageSize = event.pageSize;
    this.loadMessages();
  }

}
