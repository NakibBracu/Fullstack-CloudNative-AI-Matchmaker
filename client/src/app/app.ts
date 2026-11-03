import { Component, inject, OnInit, signal } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { Nav } from '../layout/nav/nav';
import { ConfirmDialog } from '../shared/confirm-dialog/confirm-dialog';
import { Footer } from '../shared/footer/footer';
import { Sidebar } from '../layout/sidebar/sidebar';
import { VideoCallComponent } from '../features/video-call/video-call';
import { PresenceService } from '../core/services/presence-service';
import { VideoCallService } from '../core/services/video-call-service';
import { AccountService } from '../core/services/account-service';
import { IncomingVideoCall, VideoCall } from '../types/video-call';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, Nav, ConfirmDialog, Footer, Sidebar, VideoCallComponent],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  protected router = inject(Router);
  isSidebarOpen = signal(false);

  protected presenceService = inject(PresenceService);
  protected videoCallService = inject(VideoCallService);
  protected accountService = inject(AccountService);

  ngOnInit() {
    const savedTheme = localStorage.getItem('theme') || 'light';
    document.documentElement.setAttribute('data-theme', savedTheme);
    // Attempt to load the user from the HttpOnly cookie on page refresh
    this.accountService.getCurrentUserFromCookie().subscribe({
      next: () => console.log('Session restored from cookie'),
      error: () => {
         // No valid cookie exists, user stays logged out. 
         // Optional: Clear any residual state here if needed.
      }
    });
  }

  async acceptCall(call: IncomingVideoCall) {
    try {
      await this.presenceService.acceptVideoCall(call.callerId, call.callId);
      const currentUser = this.accountService.currentUser();
      if (!currentUser) return;

      const videoCall: VideoCall = {
        callId: call.callId,
        roomName: call.roomName,
        callerId: call.callerId,
        callerDisplayName: call.callerDisplayName,
        recipientId: currentUser.id,
      };

      this.videoCallService.setActiveCall(videoCall);
      this.presenceService.incomingVideoCall.set(null);
    } catch (error) {
      console.error('Unable to accept video call:', error);
    }
  }

  async rejectCall(call: IncomingVideoCall) {
    try {
      await this.presenceService.rejectVideoCall(call.callerId, call.callId);
      this.presenceService.incomingVideoCall.set(null);
    } catch (error) {
      console.error('Unable to reject video call:', error);
    }
  }

  async endVideoCall(call: VideoCall) {
    try {
      const currentUserId = this.accountService.currentUser()?.id;
      const otherUserId = call.callerId === currentUserId ? call.recipientId : call.callerId;
      if (!otherUserId) return;

      await this.presenceService.endVideoCall(otherUserId, call.callId);
    } catch (error) {
      console.error('Unable to end video call:', error);
    }
    this.videoCallService.setActiveCall(null);
  }

  async cancelOutboundCall(call: any) {
    try {
      await this.presenceService.endVideoCall(call.recipientId, call.callId);
    } catch (error) {
      console.error(error);
    }
    this.presenceService.outboundVideoCall.set(null);
    this.videoCallService.setActiveCall(null);
  }
}
