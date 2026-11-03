import { inject, Injectable, signal } from '@angular/core';
import { environment } from '../../environments/environment';
import { VideoCall } from '../../types/video-call';
import { HttpClient } from '@angular/common/http';

@Injectable({
  providedIn: 'root'
})
export class VideoCallService {
   private http = inject(HttpClient);

  private baseUrl = environment.apiUrl + 'videocalls/';

  activeCall = signal<VideoCall | null>(null);

  startCall(recipientId: string) {
    return this.http.post<VideoCall>(
      this.baseUrl + recipientId,
      {}
    );
  }

  setActiveCall(call: VideoCall | null) {
    this.activeCall.set(call);
  }
}
