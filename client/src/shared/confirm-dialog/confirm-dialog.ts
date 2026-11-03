import { Component, ElementRef, ViewChild } from '@angular/core';
import { ConfirmDialogService } from '../../core/services/confirm-dialog-service';

@Component({
  selector: 'app-confirm-dialog',
  imports: [],
  templateUrl: './confirm-dialog.html',
  styleUrl: './confirm-dialog.css',
})
export class ConfirmDialog {
  @ViewChild('dialogRef') dialogRef!: ElementRef<HTMLDialogElement>;
  message = 'Are you sure?';

  constructor(private confirmDialogService: ConfirmDialogService) {
    this.confirmDialogService.register(this);
  }

  private resolver: ((value: boolean) => void) | null = null; // Resolver function for the Promise

  open(message: string): Promise<boolean> {
    this.message = message; // Set the message to display in the dialog
    this.dialogRef.nativeElement.showModal(); // Show the dialog
    // Return a Promise that will be resolved when the user makes a choice
    return new Promise((resolve) => {
      this.resolver = resolve;
    });
  }

  confirm() {
    this.dialogRef.nativeElement.close(); // Close the dialog
    this.resolver?.(true); // Resolve the Promise with true (user confirmed)
    this.resolver = null; // Reset the resolver
  }

  cancel() {
    this.dialogRef.nativeElement.close(); // Close the dialog
    this.resolver?.(false); // Resolve the Promise with false (user canceled)
    this.resolver = null; // Reset the resolver
  }
}
