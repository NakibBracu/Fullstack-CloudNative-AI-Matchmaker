import {
  AfterViewInit,
  Component,
  ElementRef,
  input,
  OnDestroy,
  ViewChild,
  inject,
  output,
  NgZone,
} from '@angular/core';
import { VideoCall } from '../../types/video-call';
import { environment } from '../../environments/environment';
import { ToastService } from '../../core/services/toast-service';

declare var JitsiMeetExternalAPI: any;

@Component({
  selector: 'app-video-call',
  imports: [],
  templateUrl: './video-call.html',
  styleUrl: './video-call.css',
})
export class VideoCallComponent implements AfterViewInit, OnDestroy {
  call = input.required<VideoCall>();
  displayName = input.required<string>();
  callEnded = output<void>();
  participantConnected = output<void>();

  @ViewChild('jitsiContainer', { static: true })
  jitsiContainer!: ElementRef<HTMLDivElement>;

  private jitsiApi?: any;
  private toastr = inject(ToastService);
  private zone = inject(NgZone);
  private isDestroyed = false;

  private loadJitsiScript(): Promise<void> {
    return new Promise((resolve, reject) => {
      if (typeof JitsiMeetExternalAPI !== 'undefined') {
        resolve();
        return;
      }
      const script = document.createElement('script');
      
      // Dynamically load the script from your self-hosted Jitsi domain
      // Ensure environment.jitsiUrl doesn't have a trailing slash, or format accordingly.
      // Example assumes environment.jitsiUrl is 'meet.yourdomain.com'
      script.src = `https://${environment.jitsiUrl}/external_api.js`; 
      
      script.async = true;
      script.onload = () => resolve();
      script.onerror = () => reject('Failed to load Jitsi script');
      document.body.appendChild(script);
    });
  }

  async ngAfterViewInit(): Promise<void> {
    try {
      await this.loadJitsiScript();
    } catch (error) {
      console.error('Jitsi script failed to load. Check network tab for ERR_CONNECTION_REFUSED or timeout:', error);
      this.toastr.error('Failed to connect to the video server.');
      return;
    }

    // Fix for ghost room bug
    if (this.isDestroyed) return;

    const call = this.call();
    let isVideoMuted = false;

    try {
      const stream = await navigator.mediaDevices.getUserMedia({ video: true });
      stream.getTracks().forEach((track) => track.stop());
    } catch (error: any) {
      isVideoMuted = true;
    }

    const safeRoomName = call.roomName.replace(/[^a-zA-Z0-9]/g, '');
    this.jitsiApi = new JitsiMeetExternalAPI(environment.jitsiUrl, {
      roomName: safeRoomName,
      width: '100%',
      height: '100%',
      parentNode: this.jitsiContainer.nativeElement,
      userInfo: { displayName: this.displayName() },
      configOverwrite: { startWithAudioMuted: false, startWithVideoMuted: isVideoMuted },
      interfaceConfigOverwrite: { TILE_VIEW_MAX_COLUMNS: 2 },
    });

    this.jitsiApi.addEventListener('readyToClose', () => {
      this.zone.run(() => {
        this.closeMeeting();
        this.callEnded.emit();
      });
    });

    // Native detection for when the recipient enters the Jitsi room
    this.jitsiApi.addEventListener('participantJoined', (participant: any) => {
      this.zone.run(() => {
        this.participantConnected.emit();
      });
    });
  }

  hangup(): void {
    this.jitsiApi?.executeCommand('hangup');
    setTimeout(() => {
      this.closeMeeting();
      this.callEnded.emit();
    }, 500);
  }

  closeMeeting(): void {
    this.jitsiApi?.dispose();
    this.jitsiApi = undefined;
  }

  ngOnDestroy(): void {
    this.isDestroyed = true;
    this.closeMeeting();
  }
}
