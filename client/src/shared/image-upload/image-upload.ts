import { Component, input, output, signal } from '@angular/core';

@Component({
  selector: 'app-image-upload',
  imports: [],
  templateUrl: './image-upload.html',
  styleUrl: './image-upload.css',
})
export class ImageUpload {
  protected imageSrc = signal<string | ArrayBuffer | null | undefined>(null);
  protected errorMessage = signal<string | null>(null);
  protected isDragging = false;
  private fileToUpload?: File | null = null;

  uploadFile = output<File>();
  loading = input<boolean>(false);

  // Validation constants
  private readonly MAX_FILE_SIZE = 5 * 1024 * 1024; // 5MB
  private readonly ALLOWED_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

  onDragOver(event: DragEvent) {
    event.preventDefault();
    event.stopPropagation();
    this.isDragging = true;
  }

  onDragLeave(event: DragEvent) {
    event.preventDefault();
    event.stopPropagation();
    this.isDragging = false;
  }

  onDrop(event: DragEvent) {
    event.preventDefault();
    event.stopPropagation();
    this.isDragging = false;

    if (event.dataTransfer?.files.length) {
      this.handleFile(event.dataTransfer.files[0]);
    }
  }

  // Added handler for click-to-upload
  onFileSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    if (input.files?.length) {
      this.handleFile(input.files[0]);
    }
  }

  private handleFile(file: File) {
    this.errorMessage.set(null); // Reset error

    // Validate type
    if (!this.ALLOWED_TYPES.includes(file.type)) {
      this.errorMessage.set('Only JPG, PNG, and WEBP files are allowed.');
      return;
    }

    // Validate size
    if (file.size > this.MAX_FILE_SIZE) {
      this.errorMessage.set('File size cannot exceed 5MB.');
      return;
    }

    this.fileToUpload = file;
    this.previewImage(file);
  }

  private previewImage(file: File) {
    const reader = new FileReader();
    reader.onload = (e) => {
      this.imageSrc.set(e.target?.result);
    };
    reader.readAsDataURL(file);
  }

  onCancel() {
    this.fileToUpload = null;
    this.imageSrc.set(null);
    this.errorMessage.set(null);
  }

  onUploadFile() {
    if (this.fileToUpload) {
      this.uploadFile.emit(this.fileToUpload);
    }
  }
}
